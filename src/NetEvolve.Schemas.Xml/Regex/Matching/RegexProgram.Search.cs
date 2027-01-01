namespace NetEvolve.Schemas.Xml.Regex.Matching;

using System;
using System.Buffers;
using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Text.Unicode;

// The search of the XPath dialect.
public sealed partial class RegexProgram
{
    // The backtracking stack holds three integers per entry; it starts with room for this many entries and doubles.
    private const int InitialStackEntries = 256;

    // The kinds of backtracking stack entry: an alternative to try (the program counter and the position), or the old value of
    // a slot to restore (the slot and the value).
    private const int BranchEntry = 0;
    private const int RestoreEntry = 1;

    // The state of the leftmost-first simulation: the program counters in the order of the pattern, each with the index its
    // thread started at.
    private ref struct ThreadList
    {
        public readonly Span<int> Dense;
        public readonly Span<int> Starts;
        private readonly Span<int> _sparse;
        public int Count;

        public ThreadList(Span<int> dense, Span<int> sparse, Span<int> starts)
        {
            Dense = dense;
            _sparse = sparse;
            Starts = starts;
            Count = 0;
        }

        public void Clear() => Count = 0;

        public bool Add(int pc, int start)
        {
            var slot = _sparse[pc];
            if ((uint)slot < (uint)Count && Dense[slot] == pc)
            {
                return false;
            }

            _sparse[pc] = Count;
            Starts[Count] = start;
            Dense[Count++] = pc;
            return true;
        }
    }

    private RegexMatchResult Search(
        ReadOnlySpan<char> input,
        int startIndex,
        RegexStepLimits limits,
        out int index,
        out int length,
        out long steps
    ) => Search(input, startIndex, StepCeiling(limits), out index, out length, out steps);

    // The ceiling that applies to this program: the backtracking steps for a pattern with a back reference or a lookaround assertion, else the NFA steps.
    internal long StepCeiling(RegexStepLimits? limits)
    {
        var effective = limits ?? RegexStepLimits.Default;
        return _backtracking ? effective.MaxBacktrackSteps : effective.MaxNfaSteps;
    }

    private RegexMatchResult Search(
        ReadOnlySpan<char> input,
        int startIndex,
        long maxSteps,
        out int index,
        out int length,
        out long steps
    )
    {
        if (_backtracking)
        {
            return Backtrack(input, startIndex, maxSteps, out index, out length, out steps);
        }

        if (_counters.Length != 0)
        {
            return SimulateCounted(input, startIndex, maxSteps, out index, out length, out steps);
        }

        var size = _program.Length;
        if (size <= StackProgramSize)
        {
            // Sized to the program: the runtime zeroes the whole stack allocation on every call.
            Span<int> stack = stackalloc int[(8 * size) + 2];
            return Simulate(input, startIndex, maxSteps, stack, out index, out length, out steps);
        }

        var rented = ArrayPool<int>.Shared.Rent((8 * size) + 2);
        try
        {
            return Simulate(input, startIndex, maxSteps, rented, out index, out length, out steps);
        }
        finally
        {
            ArrayPool<int>.Shared.Return(rented);
        }
    }

    // Pike's simulation with the threads in priority order: a thread that reaches the end of the program cuts every thread of
    // lower priority, later starts come last, so the result is the leftmost match that the order of the pattern prefers.
    private RegexMatchResult Simulate(
        ReadOnlySpan<char> input,
        int startIndex,
        long maxSteps,
        Span<int> buffer,
        out int index,
        out int length,
        out long steps
    )
    {
        var size = _program.Length;
        var current = new ThreadList(buffer.Slice(0, size), buffer.Slice(size, size), buffer.Slice(2 * size, size));
        var next = new ThreadList(
            buffer.Slice(3 * size, size),
            buffer.Slice(4 * size, size),
            buffer.Slice(5 * size, size)
        );
        var pending = buffer.Slice(6 * size, (2 * size) + 2);
        steps = 0;
        index = -1;
        length = 0;
        var matched = false;
        var position = startIndex;
        while (true)
        {
            if (!matched && !AddThread(ref current, pending, 0, position, input, position, maxSteps, ref steps))
            {
                index = -1;
                return RegexMatchResult.Aborted;
            }

            var following = position;
            var codePoint = position < input.Length ? NextCodePoint(input, ref following) : -1;
            next.Clear();
            for (var i = 0; i < current.Count; i++)
            {
                var pc = current.Dense[i];
                if (_program[pc].Opcode == Opcode.Match)
                {
                    matched = true;
                    index = current.Starts[i];
                    length = position - index;
                    break;
                }

                if (
                    codePoint >= 0
                    && Accepts(_program[pc], codePoint)
                    && !AddThread(ref next, pending, pc + 1, current.Starts[i], input, following, maxSteps, ref steps)
                )
                {
                    index = -1;
                    return RegexMatchResult.Aborted;
                }
            }

            if (position >= input.Length || (matched && next.Count == 0))
            {
                return matched ? RegexMatchResult.Match : RegexMatchResult.NoMatch;
            }

            var swap = current;
            current = next;
            next = swap;
            position = following;
        }
    }

    // Adds a thread and everything it reaches without consuming a character, depth first so that the preferred branch of a split
    // comes first in the list; an anchor that does not hold at the position ends the thread.
    private bool AddThread(
        ref ThreadList list,
        Span<int> pending,
        int pc,
        int start,
        ReadOnlySpan<char> input,
        int position,
        long maxSteps,
        ref long steps
    )
    {
        var top = 0;
        pending[top++] = pc;
        while (top > 0)
        {
            pc = pending[--top];
            if (!list.Add(pc, start))
            {
                continue;
            }

            if (steps >= maxSteps)
            {
                return false;
            }

            steps++;
            var instruction = _program[pc];
            switch (instruction.Opcode)
            {
                case Opcode.Split:
                    pending[top++] = instruction.B;
                    pending[top++] = instruction.A;
                    break;
                case Opcode.Jump:
                    pending[top++] = instruction.A;
                    break;
                case Opcode.AssertStart when StartHolds(input, position, instruction.A != 0):
                case Opcode.AssertEnd when EndHolds(input, position, instruction.A != 0):
                case Opcode.Word when WordHolds(input, position, instruction):
                    pending[top++] = pc + 1;
                    break;
                default:
                    break;
            }
        }

        return true;
    }

    // ^: the start of the input, or in the multi-line mode the position after a newline unless that newline ends the input.
    private static bool StartHolds(ReadOnlySpan<char> input, int position, bool multiLine) =>
        position == 0 || (multiLine && position < input.Length && input[position - 1] == '\n');

    // $: the end of the input, or in the multi-line mode the position before a newline; the end of an input that ends with a
    // newline is not a line end in the multi-line mode.
    private static bool EndHolds(ReadOnlySpan<char> input, int position, bool multiLine) =>
        position == input.Length
            ? !multiLine || input.Length == 0 || input[input.Length - 1] != '\n'
            : multiLine && input[position] == '\n';

    // The machine for patterns with a back reference: it tries the paths of the pattern in the order of preference, one start
    // position after the other, and takes back the captures of a path that failed.
    private RegexMatchResult Backtrack(
        ReadOnlySpan<char> input,
        int startIndex,
        long maxSteps,
        out int index,
        out int length,
        out long steps
    )
    {
        steps = 0;
        index = -1;
        length = 0;
        var slots = ArrayPool<int>.Shared.Rent(_slotCount);
        var stack = ArrayPool<int>.Shared.Rent(3 * InitialStackEntries);
        try
        {
            for (var begin = startIndex; ; )
            {
                slots.AsSpan(0, _slotCount).Fill(-1);
                var result = TryAt(input, begin, maxSteps, ref steps, slots, ref stack, out var end);
                if (result == RegexMatchResult.Match)
                {
                    index = begin;
                    length = end - begin;
                    return result;
                }

                if (result == RegexMatchResult.Aborted || begin >= input.Length)
                {
                    return result;
                }

                _ = NextCodePoint(input, ref begin);
            }
        }
        finally
        {
            ArrayPool<int>.Shared.Return(slots);
            ArrayPool<int>.Shared.Return(stack);
        }
    }

    private RegexMatchResult TryAt(
        ReadOnlySpan<char> input,
        int begin,
        long maxSteps,
        ref long steps,
        int[] slots,
        ref int[] stack,
        out int end
    )
    {
        var top = 0;
        return Run(input, 0, begin, maxSteps, ref steps, slots, ref stack, ref top, out end);
    }

    // Runs the program from an instruction at a position until a Match, or a LookEnd, is reached; the entries of the stack above its
    // height at the start belong to this run, and a failure is the stack back at that height. The steps are one budget for the whole search,
    // however deeply the assertions nest.
    private RegexMatchResult Run(
        ReadOnlySpan<char> input,
        int pc,
        int begin,
        long maxSteps,
        ref long steps,
        int[] slots,
        ref int[] stack,
        ref int top,
        out int end
    )
    {
        end = -1;
        var baseTop = top;
        var position = begin;
        while (true)
        {
            if (steps >= maxSteps)
            {
                return RegexMatchResult.Aborted;
            }

            steps++;
            var instruction = _program[pc];
            var succeeded = true;
            switch (instruction.Opcode)
            {
                case Opcode.Match:
                    end = position;
                    return RegexMatchResult.Match;
                case Opcode.LookEnd:
                    // The precondition of a lookbehind must end where the assertion is; the other alternatives are tried otherwise.
                    if (RegexAssertion.IsBehind(instruction.A) && position != begin)
                    {
                        succeeded = false;
                        break;
                    }

                    end = position;
                    return RegexMatchResult.Match;
                case Opcode.Look:
                    var inner = RunLook(input, pc, position, maxSteps, ref steps, slots, ref stack, ref top);
                    if (inner == RegexMatchResult.Aborted)
                    {
                        return inner;
                    }

                    if (inner == RegexMatchResult.Match)
                    {
                        pc = instruction.B;
                        continue;
                    }

                    succeeded = false;
                    break;
                case Opcode.Word:
                    succeeded = WordHolds(input, position, instruction);
                    break;
                case Opcode.Back:
                    succeeded = StepBack(input, ref position, instruction.A);
                    break;
                case Opcode.Split:
                    Push(ref stack, ref top, BranchEntry, instruction.B, position);
                    pc = instruction.A;
                    continue;
                case Opcode.Jump:
                    pc = instruction.A;
                    continue;
                case Opcode.Save:
                case Opcode.Mark:
                    var slot = instruction.Opcode == Opcode.Save ? instruction.A : _captureSlots + instruction.A;
                    Push(ref stack, ref top, RestoreEntry, slot, slots[slot]);
                    slots[slot] = position;
                    break;
                case Opcode.Progress:
                    // An iteration that matched the empty string leaves the loop instead of repeating forever.
                    // In a counted loop that holds only once the minimum is reached.
                    if (
                        slots[_captureSlots + instruction.A] == position
                        && (
                            instruction.B == 0
                            || slots[_counterBase + instruction.B - 1] >= _counters[instruction.B - 1].Min
                        )
                    )
                    {
                        pc++;
                    }

                    break;
                case Opcode.Unset:
                    SetSlot(ref stack, ref top, slots, 2 * instruction.A, -1);
                    SetSlot(ref stack, ref top, slots, (2 * instruction.A) + 1, -1);
                    break;
                case Opcode.CounterInit:
                    SetSlot(ref stack, ref top, slots, _counterBase + instruction.A, 0);
                    break;
                case Opcode.CounterNext:
                    var counter = _counterBase + instruction.A;
                    var info = _counters[instruction.A];
                    SetSlot(
                        ref stack,
                        ref top,
                        slots,
                        counter,
                        info.Max == RegexNode.Unbounded && slots[counter] >= info.Min
                            ? slots[counter]
                            : slots[counter] + 1
                    );
                    break;
                case Opcode.CounterTest:
                    var test = _counters[instruction.A];
                    var count = slots[_counterBase + instruction.A];
                    if (count < test.Min)
                    {
                        break;
                    }

                    if (test.Max != RegexNode.Unbounded && count >= test.Max)
                    {
                        pc = test.Exit;
                        continue;
                    }

                    // The preferred way is the body for a greedy repeat and the exit for a reluctant one; the other is pushed.
                    if (test.Lazy)
                    {
                        Push(ref stack, ref top, BranchEntry, pc + 1, position);
                        pc = test.Exit;
                        continue;
                    }

                    Push(ref stack, ref top, BranchEntry, test.Exit, position);
                    break;
                case Opcode.AssertStart:
                case Opcode.AssertEnd:
                case Opcode.BackRef:
                    succeeded = Check(input, ref position, instruction, slots);
                    break;
                default:
                    succeeded = Consume(input, ref position, instruction);
                    break;
            }

            if (succeeded)
            {
                pc++;
                continue;
            }

            if (!Resume(ref top, baseTop, stack, slots, out pc, out position))
            {
                return RegexMatchResult.NoMatch;
            }
        }
    }

    // A lookaround assertion at a position: Match when it holds, NoMatch when it does not, with the captures of a positive assertion kept
    // and those of a negative one undone. The precondition is matched once: the first way that works decides, as the draft says, and the
    // choices it left are dropped, so an assertion never multiplies the work of the pattern around it.
    private RegexMatchResult RunLook(
        ReadOnlySpan<char> input,
        int pc,
        int position,
        long maxSteps,
        ref long steps,
        int[] slots,
        ref int[] stack,
        ref int top
    )
    {
        var kind = _program[pc].A;
        var baseTop = top;
        var holds = Run(input, pc + 1, position, maxSteps, ref steps, slots, ref stack, ref top, out _);
        if (holds == RegexMatchResult.Aborted)
        {
            return holds;
        }

        if (RegexAssertion.IsNegative(kind))
        {
            if (holds == RegexMatchResult.Match)
            {
                Unwind(ref top, baseTop, stack, slots);
                return RegexMatchResult.NoMatch;
            }

            return RegexMatchResult.Match;
        }

        if (holds == RegexMatchResult.Match)
        {
            KeepRestores(ref top, baseTop, stack);
        }

        return holds;
    }

    // Takes back every capture made above the base of the stack and drops the entries.
    private static void Unwind(ref int top, int baseTop, int[] stack, int[] slots)
    {
        while (top > baseTop)
        {
            top -= 3;
            if (stack[top] == RestoreEntry)
            {
                slots[stack[top + 1]] = stack[top + 2];
            }
        }
    }

    // Drops the alternatives above the base of the stack and keeps the restore entries, so that the captures of the assertion stay
    // and a later backtrack still takes them back.
    private static void KeepRestores(ref int top, int baseTop, int[] stack)
    {
        var write = baseTop;
        for (var read = baseTop; read < top; read += 3)
        {
            if (stack[read] == RestoreEntry)
            {
                stack[write] = stack[read];
                stack[write + 1] = stack[read + 1];
                stack[write + 2] = stack[read + 2];
                write += 3;
            }
        }

        top = write;
    }

    // \b holds where exactly one of the code points before and after the position is a word character; \B where both or neither are.
    private bool WordHolds(ReadOnlySpan<char> input, int position, in Instruction instruction)
    {
        var set = _sets[instruction.B];
        var before = false;
        if (position > 0)
        {
            var index = position;
            before = set.Contains(PreviousCodePoint(input, ref index));
        }

        var after = false;
        if (position < input.Length)
        {
            var index = position;
            after = set.Contains(NextCodePoint(input, ref index));
        }

        return (before != after) == (instruction.A == 0);
    }

    private static bool StepBack(ReadOnlySpan<char> input, ref int position, int codePoints)
    {
        for (var i = 0; i < codePoints; i++)
        {
            if (position <= 0)
            {
                return false;
            }

            _ = PreviousCodePoint(input, ref position);
        }

        return true;
    }

    private static void SetSlot(ref int[] stack, ref int top, int[] slots, int slot, int value)
    {
        Push(ref stack, ref top, RestoreEntry, slot, slots[slot]);
        slots[slot] = value;
    }

    // The instructions that test the position or the text without taking a character from the pattern.
    private static bool Check(ReadOnlySpan<char> input, ref int position, in Instruction instruction, int[] slots) =>
        instruction.Opcode switch
        {
            Opcode.AssertStart => StartHolds(input, position, instruction.A != 0),
            Opcode.AssertEnd => EndHolds(input, position, instruction.A != 0),
            _ => MatchBackReference(input, ref position, instruction, slots),
        };

    private bool Consume(ReadOnlySpan<char> input, ref int position, in Instruction instruction)
    {
        if (position >= input.Length)
        {
            return false;
        }

        var following = position;
        if (!Accepts(instruction, NextCodePoint(input, ref following)))
        {
            return false;
        }

        position = following;
        return true;
    }

    // Back to the latest alternative, undoing the captures made since; false when there is none.
    private static bool Resume(ref int top, int baseTop, int[] stack, int[] slots, out int pc, out int position)
    {
        while (top > baseTop)
        {
            top -= 3;
            if (stack[top] == RestoreEntry)
            {
                slots[stack[top + 1]] = stack[top + 2];
                continue;
            }

            pc = stack[top + 1];
            position = stack[top + 2];
            return true;
        }

        pc = 0;
        position = 0;
        return false;
    }

    private static void Push(ref int[] stack, ref int top, int kind, int x, int y)
    {
        if (top + 3 > stack.Length)
        {
            var bigger = ArrayPool<int>.Shared.Rent(stack.Length * 2);
            Array.Copy(stack, bigger, top);
            ArrayPool<int>.Shared.Return(stack);
            stack = bigger;
        }

        stack[top++] = kind;
        stack[top++] = x;
        stack[top++] = y;
    }

    // A back reference to a group that took no part in the match matches the empty string.
    private static bool MatchBackReference(
        ReadOnlySpan<char> input,
        ref int position,
        in Instruction instruction,
        int[] slots
    )
    {
        var from = slots[2 * instruction.A];
        var to = slots[(2 * instruction.A) + 1];
        if (from < 0 || to < 0)
        {
            return true;
        }

        var length = to - from;
        if (instruction.B == 0)
        {
            if (
                position + length > input.Length
                || !input.Slice(from, length).SequenceEqual(input.Slice(position, length))
            )
            {
                return false;
            }

            position += length;
            return true;
        }

        // Case-blind: every code point of the captured text must be a case variant of the one at the same place.
        var captured = from;
        var current = position;
        while (captured < to)
        {
            if (current >= input.Length)
            {
                return false;
            }

            var expected = NextCodePoint(input, ref captured);
            var actual = NextCodePoint(input, ref current);
            if (expected != actual && UnicodeTables.SimpleCaseFold(expected) != UnicodeTables.SimpleCaseFold(actual))
            {
                return false;
            }
        }

        position = current;
        return true;
    }
}
