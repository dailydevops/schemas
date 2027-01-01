namespace NetEvolve.Schemas.Xml.Regex.Matching;

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Regex.XPathDialect;

public sealed partial class RegexProgram
{
    private enum Opcode
    {
        Char,
        Set,
        Any,
        Split,
        Jump,
        Match,

        // The wildcard of the dot-all mode.
        AnyAll,

        // Records the position in a capture slot (A); only in programs with back references.
        Save,

        // Records the position at the start of a loop iteration in a loop slot (A); only in programs with back references.
        Mark,

        // Ends a loop iteration: leaves the loop when the iteration matched the empty string, so an empty body cannot spin.
        Progress,

        // The anchors; A is 1 in the multi-line mode.
        AssertStart,
        AssertEnd,

        // Matches the text of capture group A again; B is 1 when the comparison ignores case.
        BackRef,

        // Sets capture group A back to "took no part"; on the way around a skipped optional part, see EmitUnset. Only in programs
        // with back references.
        Unset,

        // The counter machine of large counted repeats: A is the counter. Init sets it to zero, Test chooses between the body
        // and the exit by the counter and the bounds of its CounterInfo, Next counts one iteration.
        CounterInit,
        CounterTest,
        CounterNext,

        // XPath 4.0 assertions, run by the backtracking machine only. Word: a word boundary (A is 0) or none (A is 1) at the position,
        // B is the set of the word characters. Look: a lookahead or lookbehind assertion of the kind A (a RegexAssertion kind) whose
        // precondition follows up to its LookEnd; B is the instruction after the LookEnd. LookEnd: the end of the precondition.
        // Back: steps A code points back, for a lookbehind alternative of A characters; it fails when the input has fewer.
        Word,
        Look,
        LookEnd,
        Back,
    }

    [StructLayout(LayoutKind.Auto)]
    private readonly struct Instruction
    {
        public Instruction(Opcode opcode, int a, int b)
        {
            Opcode = opcode;
            A = a;
            B = b;
        }

        public Opcode Opcode { get; }

        public int A { get; }

        public int B { get; }
    }

    // A sparse set of program counters: constant-time membership and clear, no initialization of the arrays.
    private ref struct StateSet
    {
        public readonly Span<int> Dense;
        private readonly Span<int> _sparse;
        public int Count;

        public StateSet(Span<int> dense, Span<int> sparse)
        {
            Dense = dense;
            _sparse = sparse;
            Count = 0;
        }

        public void Clear() => Count = 0;

        public bool Add(int pc)
        {
            var slot = _sparse[pc];
            if ((uint)slot < (uint)Count && Dense[slot] == pc)
            {
                return false;
            }

            _sparse[pc] = Count;
            Dense[Count++] = pc;
            return true;
        }
    }

    // Compiles at most MaxProgramSize instructions; the first error wins and stops all emission.
    private sealed class Emitter : IDisposable
    {
        // The most tree nodes one compilation visits; a counted repeat over a body that emits little, such as empty groups,
        // visits the body once per iteration without growing the program.
        private const long MaxVisits = 4_000_000;

        // Per node index: the value plus one, zero while it is not computed.
        // Rented for the compilation only: a program is small and the caches die with the emitter.
        private long[]? _minLengths;
        private long[]? _expandedSizes;
        private readonly int _nodeCount;
        private long _visits;
        private readonly RegexNode[] _nodes;
        private readonly bool _xpath;

        // The XSD dialect with the switch AcceptPatternAnchors emits anchors too.
        public bool AllowAnchors { get; set; }
        private readonly RegexOptions _options;
        private readonly bool _backtracking;
        private readonly int _counterThreshold;
        private readonly List<Instruction> _code = [];
        private readonly List<CounterInfo> _counters = [];

        // A counted repeat whose expanded size exceeds the counter threshold runs on counter instructions; a negative
        // threshold never uses them.
        public Emitter(
            ReadOnlySpan<RegexNode> nodes,
            bool xpath,
            RegexOptions options,
            bool backtracking,
            int counterThreshold = -1
        )
            : this(nodes.ToArray(), nodes.Length, xpath, options, backtracking, counterThreshold) { }

        // The first nodeCount entries of the array are the tree; the emitter reads the array and never writes it.
        public Emitter(
            RegexNode[] nodes,
            int nodeCount,
            bool xpath,
            RegexOptions options,
            bool backtracking,
            int counterThreshold = -1
        )
        {
            _counterThreshold = counterThreshold;
            _nodes = nodes;
            _nodeCount = nodeCount;
            _xpath = xpath;
            _options = options;
            _backtracking = backtracking;
        }

        public void Dispose()
        {
            Return(ref _minLengths);
            Return(ref _expandedSizes);
        }

        private static void Return(ref long[]? cache)
        {
            if (cache is not null)
            {
                ArrayPool<long>.Shared.Return(cache);
                cache = null;
            }
        }

        // A cache holds, per node index, the value plus one, and zero while it is not computed.
        private long[] Rent()
        {
            var cache = ArrayPool<long>.Shared.Rent(_nodeCount);
            Array.Clear(cache, 0, _nodeCount);
            return cache;
        }

        public RegexError Error { get; private set; }

        // The highest capture group emitted and the highest group a back reference names.
        public int MaxGroup { get; private set; }

        public int MaxBackReference { get; private set; }

        public int LoopCount { get; private set; }

        public Instruction[] ToArray() => _code.ToArray();

        public CounterInfo[] Counters => _counters.ToArray();

        public int Add(Opcode opcode, int a, int b)
        {
            if (_code.Count >= MaxProgramSize)
            {
                Fail(RegexError.LimitExceeded);
                return _code.Count;
            }

            _code.Add(new Instruction(opcode, a, b));
            return _code.Count - 1;
        }

        public void Emit(int index, int depth)
        {
            if (index == RegexNode.NoNode || Error != RegexError.None)
            {
                return;
            }

            if (depth > MaxNesting)
            {
                Fail(RegexError.LimitExceeded);
                return;
            }

            if (++_visits > MaxVisits)
            {
                Fail(RegexError.LimitExceeded);
                return;
            }

            var node = _nodes[index];
            switch (node.Kind)
            {
                case RegexNodeKind.Character:
                    _ = Add(Opcode.Char, node.Value, 0);
                    break;
                case RegexNodeKind.Set:
                    _ = Add(Opcode.Set, node.Value, 0);
                    break;
                case RegexNodeKind.AnyChar:
                    _ = Add((_options & RegexOptions.DotAll) == RegexOptions.None ? Opcode.Any : Opcode.AnyAll, 0, 0);
                    break;
                case RegexNodeKind.Group:
                    EmitGroup(node, depth);
                    break;
                case RegexNodeKind.Concat:
                    for (var child = node.FirstChild; child != RegexNode.NoNode && Error == RegexError.None; )
                    {
                        Emit(child, depth + 1);
                        child = _nodes[child].NextSibling;
                    }

                    break;
                case RegexNodeKind.Alternation:
                    EmitAlternation(node, depth);
                    break;
                case RegexNodeKind.Repeat:
                    EmitRepeat(index, node, depth);
                    break;
                case RegexNodeKind.Anchor when _xpath || AllowAnchors:
                    EmitAnchor(node, depth);
                    break;
                case RegexNodeKind.BackReference when _xpath:
                    EmitBackReference(node);
                    break;
                case RegexNodeKind.Empty:
                    break;
                default:
                    // Anchors (other than in the switch AcceptPatternAnchors) and back references belong to the XPath dialect.
                    Fail(RegexError.ConstructNotAllowed);
                    break;
            }
        }

        private void EmitAnchor(RegexNode node, int depth)
        {
            switch (node.Value)
            {
                case RegexAssertion.WordBoundary or RegexAssertion.NotWordBoundary:
                    _ = Add(Opcode.Word, node.Value == RegexAssertion.WordBoundary ? 0 : 1, node.Min);
                    break;
                case >= RegexAssertion.LookAhead:
                    EmitLook(node, depth);
                    break;
                default:
                    _ = Add(
                        node.Value == (int)RegexAnchor.Start ? Opcode.AssertStart : Opcode.AssertEnd,
                        (_options & RegexOptions.MultiLine) == RegexOptions.None ? 0 : 1,
                        0
                    );
                    break;
            }
        }

        // Look, the precondition, LookEnd. A lookbehind steps back over each alternative of the precondition, so the alternatives may differ in length.
        private void EmitLook(RegexNode node, int depth)
        {
            var kind = node.Value;
            var look = Add(Opcode.Look, kind, 0);
            if (RegexAssertion.IsBehind(kind))
            {
                EmitLookBehind(node.FirstChild, depth + 1);
            }
            else
            {
                Emit(node.FirstChild, depth + 1);
            }

            _ = Add(Opcode.LookEnd, kind, 0);
            Patch(look, b: _code.Count);
        }

        private void EmitLookBehind(int body, int depth)
        {
            if (_nodes[body].Kind != RegexNodeKind.Alternation)
            {
                EmitBehindAlternative(body, depth);
                return;
            }

            var jumps = new List<int>();
            for (var child = _nodes[body].FirstChild; child != RegexNode.NoNode && Error == RegexError.None; )
            {
                var following = _nodes[child].NextSibling;
                if (following == RegexNode.NoNode)
                {
                    EmitBehindAlternative(child, depth);
                    break;
                }

                var split = Add(Opcode.Split, _code.Count + 1, 0);
                EmitBehindAlternative(child, depth);
                jumps.Add(Add(Opcode.Jump, 0, 0));
                Patch(split, b: _code.Count);
                child = following;
            }

            foreach (var jump in jumps)
            {
                Patch(jump, a: _code.Count);
            }
        }

        // The parser has checked that an alternative is one character or a sequence of single characters.
        private void EmitBehindAlternative(int alternative, int depth)
        {
            var length = 0;
            if (_nodes[alternative].Kind == RegexNodeKind.Concat)
            {
                for (
                    var child = _nodes[alternative].FirstChild;
                    child != RegexNode.NoNode;
                    child = _nodes[child].NextSibling
                )
                {
                    length++;
                }
            }
            else
            {
                length = 1;
            }

            _ = Add(Opcode.Back, length, 0);
            Emit(alternative, depth + 1);
        }

        private void EmitBackReference(RegexNode node)
        {
            MaxBackReference = Math.Max(MaxBackReference, node.Value);
            _ = Add(Opcode.BackRef, node.Value, (_options & RegexOptions.IgnoreCase) == RegexOptions.None ? 0 : 1);
        }

        // A capturing group records its bounds, but only a program with back references reads them.
        private void EmitGroup(RegexNode node, int depth)
        {
            if (!_backtracking || node.Value == RegexNode.NoGroup)
            {
                Emit(node.FirstChild, depth + 1);
                return;
            }

            MaxGroup = Math.Max(MaxGroup, node.Value);
            _ = Add(Opcode.Save, 2 * node.Value, 0);
            Emit(node.FirstChild, depth + 1);
            _ = Add(Opcode.Save, (2 * node.Value) + 1, 0);
        }

        private void EmitAlternation(RegexNode node, int depth)
        {
            var jumps = new List<int>();
            for (var child = node.FirstChild; child != RegexNode.NoNode && Error == RegexError.None; )
            {
                var following = _nodes[child].NextSibling;
                if (following == RegexNode.NoNode)
                {
                    Emit(child, depth + 1);
                    break;
                }

                var split = Add(Opcode.Split, _code.Count + 1, 0);
                Emit(child, depth + 1);
                jumps.Add(Add(Opcode.Jump, 0, 0));
                Patch(split, b: _code.Count);
                child = following;
            }

            foreach (var jump in jumps)
            {
                Patch(jump, a: _code.Count);
            }
        }

        private void EmitRepeat(int index, RegexNode node, int depth)
        {
            if (node.IsLazy && !_xpath)
            {
                Fail(RegexError.ConstructNotAllowed);
                return;
            }

            // A required length beyond any input cannot match, whatever the program size; one instruction that never matches stands in.
            if (node.Min > 0 && (long)node.Min * MinLength(node.FirstChild) > int.MaxValue / 2)
            {
                _ = Add(Opcode.Char, -1, 0);
                return;
            }

            if (UsesCounters(index, node))
            {
                EmitCounted(node, depth);
                return;
            }

            // Counted repeats are expanded (AP-15 A); an empty child cannot grow the program, so it ends the loops.
            for (var i = 0; i < node.Min && Error == RegexError.None; i++)
            {
                var start = _code.Count;
                Emit(node.FirstChild, depth + 1);
                if (_code.Count == start)
                {
                    break;
                }
            }

            if (node.Max == RegexNode.Unbounded)
            {
                EmitLoop(node, depth);
                return;
            }

            // The first branch of a split is the preferred one: the body for a greedy repeat, the exit for a reluctant one.
            var splits = new List<int>();
            for (var i = node.Min; i < node.Max && Error == RegexError.None; i++)
            {
                splits.Add(node.IsLazy ? Add(Opcode.Split, 0, _code.Count + 1) : Add(Opcode.Split, _code.Count + 1, 0));
                var start = _code.Count;
                Emit(node.FirstChild, depth + 1);
                if (_code.Count == start)
                {
                    break;
                }
            }

            var exit = node.Min == 0 && node.Max == 1 && splits.Count == 1 ? EmitUnset(splits[0] + 1) : _code.Count;
            foreach (var split in splits)
            {
                if (node.IsLazy)
                {
                    Patch(split, a: exit);
                }
                else
                {
                    Patch(split, b: exit);
                }
            }
        }

        // The way that skips an optional part (? or {0,1}): a group inside it that a back reference names must not keep the text of
        // an earlier iteration of an enclosing repeat, as in Perl, so that ^((.)?a\2)+$ matches babadad. The body starting at the
        // instruction given jumps over these instructions; the result is where the skipping way goes on.
        private int EmitUnset(int body)
        {
            var end = _code.Count;
            var jump = -1;
            for (var i = body; i < end && Error == RegexError.None; i++)
            {
                // The opening Save of a group has an even slot.
                var instruction = _code[i];
                if (instruction.Opcode != Opcode.Save || instruction.A % 2 != 0 || !IsReferenced(instruction.A / 2))
                {
                    continue;
                }

                if (jump < 0)
                {
                    jump = Add(Opcode.Jump, 0, 0);
                }

                _ = Add(Opcode.Unset, instruction.A / 2, 0);
            }

            if (jump < 0)
            {
                return end;
            }

            Patch(jump, a: _code.Count);
            return jump + 1;
        }

        private bool IsReferenced(int group)
        {
            for (var i = 0; i < _nodeCount; i++)
            {
                if (_nodes[i].Kind == RegexNodeKind.BackReference && _nodes[i].Value == group)
                {
                    return true;
                }
            }

            return false;
        }

        // A repeat that expands to more than the threshold, and that is a count rather than a star, plus, or option.
        private bool UsesCounters(int index, RegexNode node) =>
            _counterThreshold >= 0
            && (node.Max == RegexNode.Unbounded ? node.Min > 1 : node.Max > 1)
            && ExpandedSize(index) > _counterThreshold;

        // An upper bound of the instructions of a subtree when every counted repeat is expanded, saturated well above any limit.
        private long ExpandedSize(int index)
        {
            var cache = _expandedSizes ??= Rent();
            var cached = cache[index];
            if (cached != 0)
            {
                return cached - 1;
            }

            var size = ComputeExpandedSize(_nodes[index]);
            cache[index] = size + 1;
            return size;
        }

        private long ComputeExpandedSize(RegexNode node)
        {
            const long Cap = 1L << 31;
            switch (node.Kind)
            {
                case RegexNodeKind.Group:
                    return Math.Min(Child(node) + (_backtracking && node.Value != RegexNode.NoGroup ? 2 : 0), Cap);
                case RegexNodeKind.Repeat:
                    var body = Child(node);
                    if (body == 0)
                    {
                        // An empty body ends the expansion loops at once.
                        return 0;
                    }

                    if (node.Max == RegexNode.Unbounded)
                    {
                        return Math.Min((body * node.Min) + body + 3, Cap);
                    }

                    // The skipping way of an optional part takes at most the size of the body for its EmitUnset instructions.
                    var unset = _backtracking && node.Min == 0 && node.Max == 1 ? body : 0;
                    return Math.Min((body * node.Max) + (node.Max - node.Min) + unset, Cap);
                case RegexNodeKind.Concat:
                case RegexNodeKind.Alternation:
                    var total = 0L;
                    for (var child = node.FirstChild; child != RegexNode.NoNode; child = _nodes[child].NextSibling)
                    {
                        // Only a non-last alternative carries the split and the jump.
                        var extra =
                            node.Kind == RegexNodeKind.Alternation && _nodes[child].NextSibling != RegexNode.NoNode
                                ? 2
                                : 0;
                        total += ExpandedSize(child) + extra;
                    }

                    return Math.Min(total, Cap);
                case RegexNodeKind.Empty:
                    return 0;
                case RegexNodeKind.Anchor:
                    return Math.Min(3 + Child(node), Cap);
                default:
                    return 1;
            }
        }

        private long Child(RegexNode node) => node.FirstChild == RegexNode.NoNode ? 0 : ExpandedSize(node.FirstChild);

        // Init, then a test that either enters the body or leaves, the body, one count, and the jump back to the test. The
        // backtracking machine also marks the iteration so that an empty one past the minimum cannot repeat forever.
        private void EmitCounted(RegexNode node, int depth)
        {
            var id = _counters.Count;
            _counters.Add(default);
            _ = Add(Opcode.CounterInit, id, 0);
            var test = Add(Opcode.CounterTest, id, 0);
            var mark = LoopCount;
            if (_backtracking)
            {
                LoopCount++;
                _ = Add(Opcode.Mark, mark, 0);
            }

            Emit(node.FirstChild, depth + 1);
            _ = Add(Opcode.CounterNext, id, 0);
            if (_backtracking)
            {
                _ = Add(Opcode.Progress, mark, id + 1);
            }

            _ = Add(Opcode.Jump, test, 0);
            _counters[id] = new CounterInfo(node.Min, node.Max, _code.Count, node.IsLazy);
        }

        // The fewest code units a subtree consumes, capped at int.MaxValue; a back reference and an anchor count as none.
        private long MinLength(int index)
        {
            if (index == RegexNode.NoNode)
            {
                return 0;
            }

            var cache = _minLengths ??= Rent();
            var cached = cache[index];
            if (cached != 0)
            {
                return cached - 1;
            }

            var length = ComputeMinLength(_nodes[index]);
            cache[index] = length + 1;
            return length;
        }

        private long ComputeMinLength(RegexNode node)
        {
            switch (node.Kind)
            {
                case RegexNodeKind.Character:
                case RegexNodeKind.Set:
                case RegexNodeKind.AnyChar:
                    return 1;
                case RegexNodeKind.Group:
                    return MinLength(node.FirstChild);
                case RegexNodeKind.Repeat:
                    return Math.Min((long)node.Min * MinLength(node.FirstChild), int.MaxValue);
                case RegexNodeKind.Concat:
                case RegexNodeKind.Alternation:
                    var alternation = node.Kind == RegexNodeKind.Alternation;
                    var total = alternation ? long.MaxValue : 0L;
                    for (var child = node.FirstChild; child != RegexNode.NoNode; child = _nodes[child].NextSibling)
                    {
                        var length = MinLength(child);
                        total = alternation ? Math.Min(total, length) : Math.Min(total + length, int.MaxValue);
                    }

                    return total == long.MaxValue ? 0 : total;
                default:
                    return 0;
            }
        }

        // An unbounded loop; the back reference machine also needs to see an iteration that consumed nothing.
        private void EmitLoop(RegexNode node, int depth)
        {
            var split = Add(Opcode.Split, 0, 0);
            var body = _code.Count;
            var mark = LoopCount;
            if (_backtracking)
            {
                LoopCount++;
                _ = Add(Opcode.Mark, mark, 0);
            }

            Emit(node.FirstChild, depth + 1);
            if (_backtracking)
            {
                _ = Add(Opcode.Progress, mark, 0);
            }

            _ = Add(Opcode.Jump, split, 0);
            if (node.IsLazy)
            {
                Patch(split, a: _code.Count, b: body);
            }
            else
            {
                Patch(split, a: body, b: _code.Count);
            }
        }

        private void Patch(int at, int? a = null, int? b = null)
        {
            if (Error == RegexError.None)
            {
                var old = _code[at];
                _code[at] = new Instruction(old.Opcode, a ?? old.A, b ?? old.B);
            }
        }

        private void Fail(RegexError error)
        {
            if (Error == RegexError.None)
            {
                Error = error;
            }
        }
    }
}
