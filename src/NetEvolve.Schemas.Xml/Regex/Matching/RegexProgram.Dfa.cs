namespace NetEvolve.Schemas.Xml.Regex.Matching;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Xml.Regex.Contracts;

// The deterministic fast path: the automaton states are built from the program on demand, and the transitions on ASCII
// characters are cached. An input outside ASCII, or a cache that is full, hands the match to the simulation. The XSD dialect
// matches the whole input; the XPath dialect searches, so every state also holds the threads of a match that starts at the
// next position, and a state that holds the end of the program answers at once.
public sealed partial class RegexProgram
{
    // The cached transitions of a state are indexed by character class, not by character.
    private const int AsciiLimit = 128;

    // The most character classes a program may have to keep the code points beyond ASCII on the automaton; a program with more
    // keeps today's behavior: ASCII input on the automaton, anything else on the simulation.
    private const int MaxDfaClasses = 255;

    // The work spent on classes (intervals times consuming instructions); a program beyond it is ASCII-only.
    private const long MaxClassWork = 1L << 21;

    // A program with more consuming instructions skips the classes: every character below 128 is its own class.
    private const int MaxClassConsumers = 1024;

    private const int MaxCodePoint = 0x10FFFF;

    // The number of automaton states one program keeps; the next state is not built and the simulation takes over.
    private const int MaxDfaStates = 256;

    // The counters all states of one program keep together (about 128 K integers, a few megabytes with the keys); no state is built
    // once they reach it, and the simulation takes over; the first state is always built.
    private const long MaxDfaCounters = 1L << 17;

    // One state: the sorted program counters of the threads that wait for a character or have reached the end. The transition
    // slots are written at most once each, with the final reference, so concurrent readers see null or the target.
    private sealed class DfaState
    {
        public readonly int[] Counters;
        public readonly bool Accepting;
        public readonly bool AcceptsAtEnd;
        public readonly DfaState?[] Next;

        public DfaState(int[] counters, bool accepting, bool acceptsAtEnd, int classCount)
        {
            Counters = counters;
            Accepting = accepting;
            AcceptsAtEnd = acceptsAtEnd;
            Next = new DfaState?[classCount];
        }

        public bool IsDead => Counters.Length == 0;
    }

    // The partition of the code points into classes that every instruction of the program treats alike: Starts holds the first
    // code point of each interval, IntervalClass the class of each interval, Ascii the class of each character below 128, and
    // Representatives one code point per class. Without NonAscii only the characters below 128 have a class.
    private sealed class Alphabet
    {
        public readonly int[] Starts;
        public readonly byte[] IntervalClass;
        public readonly byte[] Ascii;
        public readonly int[] Representatives;
        public readonly bool NonAscii;

        public Alphabet(int[] starts, byte[] intervalClass, byte[] ascii, int[] representatives, bool nonAscii)
        {
            Starts = starts;
            IntervalClass = intervalClass;
            Ascii = ascii;
            Representatives = representatives;
            NonAscii = nonAscii;
        }

        public int Count => Representatives.Length;

        public int ClassOf(int codePoint)
        {
            var index = Array.BinarySearch(Starts, codePoint);
            return IntervalClass[index >= 0 ? index : ~index - 1];
        }
    }

    // The states of a program; only the building of a state takes the lock, matching never does.
    private sealed class Dfa
    {
        private readonly object _gate = new();
        private readonly Dictionary<string, DfaState> _states = [];
        private volatile DfaState? _start;
        private volatile Alphabet? _alphabet;
        private volatile bool _full;
        private long _counterTotal;

        public bool IsFull => _full;

        public DfaState? Start => _start;

        public Alphabet? Alphabet => _alphabet;

        public int StateCount => _states.Count;

        public void SetAlphabet(Alphabet alphabet) => _alphabet = alphabet;

        public object Gate => _gate;

        public long CounterTotal => Volatile.Read(ref _counterTotal);

        public DfaState? Intern(int[] counters, bool accepting, bool acceptsAtEnd, bool start, int classCount)
        {
            // The start state of a search is the only one at the start of the input, which the closure after an end anchor sees.
            var key = (start ? "^" : string.Empty) + string.Join(",", counters);
            if (_states.TryGetValue(key, out var existing))
            {
                return existing;
            }

            if (_states.Count >= MaxDfaStates || _counterTotal >= MaxDfaCounters)
            {
                _full = true;
                return null;
            }

            _counterTotal += counters.Length;
            var created = new DfaState(counters, accepting, acceptsAtEnd, classCount);
            _states.Add(key, created);
            return created;
        }

        public void SetStart(DfaState start) => _start = start;
    }

    private readonly Dfa? _dfa;

    // The counters held by the cached automaton states, for the tests of the memory bound.
    internal long DfaCounterTotal => _dfa?.CounterTotal ?? 0;

    // The number of states built so far and the number of character classes, for the tests of the automaton.
    internal int DfaStateCount => _dfa is { } dfa ? dfa.StateCount : 0;

    internal int DfaClassCount => _dfa?.Alphabet?.Count ?? 0;

    // Whether the boolean match can run on the automaton.
    internal bool IsDeterministic => _dfa is not null;

    private bool IsSearch => _dialect == RegexDialect.XPath;

    // A program runs on the automaton when no instruction needs more than the position of the thread: no capture, loop or back
    // reference instruction, and no anchor of the multi-line mode, which looks at the neighbors of the position.
    private static bool CanRunDeterministically(Instruction[] program)
    {
        foreach (var instruction in program)
        {
            switch (instruction.Opcode)
            {
                case Opcode.Save:
                case Opcode.Mark:
                case Opcode.Progress:
                case Opcode.BackRef:
                case Opcode.Word:
                    return false;
                case Opcode.AssertStart when instruction.A != 0:
                case Opcode.AssertEnd when instruction.A != 0:
                    return false;
                default:
                    break;
            }
        }

        return true;
    }

    // The answer of the deterministic path, or null when the simulation must decide.
    private RegexMatchResult? MatchDeterministic(ReadOnlySpan<char> input)
    {
        var dfa = _dfa;
        if (dfa is null)
        {
            return null;
        }

        var state = dfa.Start ?? BuildStart(dfa);
        var alphabet = dfa.Alphabet!;
        var ascii = alphabet.Ascii;
        var search = IsSearch;
        if (search && state.Accepting)
        {
            return RegexMatchResult.Match;
        }

        for (var i = 0; i < input.Length; i++)
        {
            int cls;
            var c = input[i];
            if (c < ascii.Length)
            {
                cls = ascii[c];
            }
            else if (alphabet.NonAscii)
            {
                var position = i;
                cls = alphabet.ClassOf(NextCodePoint(input, ref position));
                i = position - 1;
            }
            else
            {
                return null;
            }

            var next = state.Next[cls] ?? BuildTransition(dfa, alphabet, state, cls);
            if (next is null)
            {
                return null;
            }

            if (next.IsDead)
            {
                return RegexMatchResult.NoMatch;
            }

            if (search && next.Accepting)
            {
                return RegexMatchResult.Match;
            }

            state = next;
        }

        return state.AcceptsAtEnd ? RegexMatchResult.Match : RegexMatchResult.NoMatch;
    }

    // The first state always fits: the cache is empty.
    private DfaState BuildStart(Dfa dfa)
    {
        lock (dfa.Gate)
        {
            if (dfa.Start is { } existing)
            {
                return existing;
            }

            var alphabet = BuildAlphabet();
            dfa.SetAlphabet(alphabet);
            var start = Intern(dfa, alphabet, Closure([0], true, false), true)!;
            dfa.SetStart(start);
            return start;
        }
    }

    private DfaState? BuildTransition(Dfa dfa, Alphabet alphabet, DfaState from, int cls)
    {
        // A full cache still serves the cached transitions; only a missing one is left to the simulation.
        if (dfa.IsFull)
        {
            return null;
        }

        lock (dfa.Gate)
        {
            var c = alphabet.Representatives[cls];
            var seeds = new List<int>();
            if (IsSearch)
            {
                // A match may also start at the next position.
                seeds.Add(0);
            }

            foreach (var pc in from.Counters)
            {
                if (Accepts(_program[pc], c))
                {
                    seeds.Add(pc + 1);
                }
            }

            var target = Intern(dfa, alphabet, Closure(seeds, false, false), false);
            if (target is not null)
            {
                // The release write publishes the target state (its counters) before readers can see the slot; readers
                // load the slot without a lock and only dereference what they read, which the memory model orders.
                Volatile.Write(ref from.Next[cls], target);
            }

            return target;
        }
    }

    private DfaState? Intern(Dfa dfa, Alphabet alphabet, int[] counters, bool start)
    {
        var accepting = false;
        foreach (var pc in counters)
        {
            accepting |= _program[pc].Opcode == Opcode.Match;
        }

        // At the end of the input an end anchor holds: the threads that wait for it move on.
        var acceptsAtEnd = accepting;
        if (IsSearch && !accepting)
        {
            foreach (var pc in Closure(counters, start, true))
            {
                acceptsAtEnd |= _program[pc].Opcode == Opcode.Match;
            }
        }

        return dfa.Intern(counters, accepting, acceptsAtEnd, start && IsSearch, alphabet.Count);
    }

    // The sorted counters of the instructions that consume a character, wait for the end of the input, or end the program,
    // reachable from the seeds through jumps and splits. A start anchor holds only at the start of the input; an end anchor
    // waits in the state unless the input ends here.
    private int[] Closure(IReadOnlyList<int> seeds, bool atStart, bool atEnd)
    {
        var seen = new bool[_program.Length];
        var stack = new Stack<int>(seeds);
        var result = new List<int>();
        while (stack.Count > 0)
        {
            var pc = stack.Pop();
            if (seen[pc])
            {
                continue;
            }

            seen[pc] = true;
            var instruction = _program[pc];
            switch (instruction.Opcode)
            {
                case Opcode.Split:
                    stack.Push(instruction.A);
                    stack.Push(instruction.B);
                    break;
                case Opcode.Jump:
                    stack.Push(instruction.A);
                    break;
                case Opcode.AssertStart when atStart:
                case Opcode.AssertEnd when atEnd:
                    stack.Push(pc + 1);
                    break;
                case Opcode.AssertStart:
                    break;
                default:
                    result.Add(pc);
                    break;
            }
        }

        result.Sort();
        return [.. result];
    }

    // Splits the code points at every boundary of every consuming instruction, then merges the intervals that all instructions
    // treat alike; the first code point of each class is its representative. Too many classes, or too much work to find them,
    // leave the characters below 128 only.
    private Alphabet BuildAlphabet()
    {
        var points = new List<int> { 0 };
        var consumers = 0;
        foreach (var instruction in _program)
        {
            switch (instruction.Opcode)
            {
                case Opcode.Char:
                    points.Add(instruction.A);
                    points.Add(instruction.A + 1);
                    consumers++;
                    break;
                case Opcode.Set:
                    _sets[instruction.A].AddBoundaries(points);
                    consumers++;
                    break;
                case Opcode.Any:
                    points.AddRange([10, 11, 13, 14]);
                    consumers++;
                    break;
                case Opcode.AnyAll:
                    consumers++;
                    break;
                default:
                    break;
            }
        }

        if (consumers > MaxClassConsumers)
        {
            return IdentityAlphabet();
        }

        points.Add(AsciiLimit);
        points.Sort();
        var all = new List<int>();
        foreach (var point in points)
        {
            if (point <= MaxCodePoint && (all.Count == 0 || all[all.Count - 1] != point))
            {
                all.Add(point);
            }
        }

        var nonAscii = (long)all.Count * consumers <= MaxClassWork;
        var starts = new List<int>();
        foreach (var point in all)
        {
            if (nonAscii || point < AsciiLimit)
            {
                starts.Add(point);
            }
        }

        var alphabet = Classify(starts, nonAscii);
        if (alphabet is null && nonAscii)
        {
            _ = starts.RemoveAll(point => point >= AsciiLimit);
            alphabet = Classify(starts, false);
        }

        return alphabet!;
    }

    // Every character below 128 is its own class; nothing beyond ASCII is mapped.
    private static Alphabet IdentityAlphabet()
    {
        var ascii = new byte[AsciiLimit];
        var identity = new int[AsciiLimit];
        for (var c = 0; c < AsciiLimit; c++)
        {
            ascii[c] = (byte)c;
            identity[c] = c;
        }

        return new Alphabet(identity, (byte[])ascii.Clone(), ascii, identity, false);
    }

    // Null when there are more classes than a byte holds, or than the limit allows.
    private Alphabet? Classify(List<int> starts, bool nonAscii)
    {
        var classes = new Dictionary<string, int>();
        var representatives = new List<int>();
        var intervalClass = new byte[starts.Count];
        var consumers = new List<int>();
        for (var pc = 0; pc < _program.Length; pc++)
        {
            if (_program[pc].Opcode is Opcode.Char or Opcode.Set or Opcode.Any or Opcode.AnyAll)
            {
                consumers.Add(pc);
            }
        }

        var signature = new char[consumers.Count];
        for (var i = 0; i < starts.Count; i++)
        {
            var codePoint = starts[i];
            for (var k = 0; k < signature.Length; k++)
            {
                signature[k] = Accepts(_program[consumers[k]], codePoint) ? '1' : '0';
            }

            var key = new string(signature);
            if (!classes.TryGetValue(key, out var id))
            {
                if (classes.Count >= MaxDfaClasses)
                {
                    return null;
                }

                id = classes.Count;
                classes.Add(key, id);
                representatives.Add(codePoint);
            }

            intervalClass[i] = (byte)id;
        }

        var starts2 = new List<int>();
        var merged = new List<byte>();
        for (var i = 0; i < starts.Count; i++)
        {
            if (merged.Count == 0 || merged[merged.Count - 1] != intervalClass[i])
            {
                starts2.Add(starts[i]);
                merged.Add(intervalClass[i]);
            }
        }

        var startArray = starts2.ToArray();
        var mergedArray = merged.ToArray();
        var alphabet = new Alphabet(startArray, mergedArray, new byte[AsciiLimit], [.. representatives], nonAscii);
        for (var c = 0; c < AsciiLimit; c++)
        {
            alphabet.Ascii[c] = (byte)alphabet.ClassOf(c);
        }

        return alphabet;
    }
}
