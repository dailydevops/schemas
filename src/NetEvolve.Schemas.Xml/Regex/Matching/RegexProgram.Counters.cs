namespace NetEvolve.Schemas.Xml.Regex.Matching;

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Xml.Regex.Contracts;

// The counter machine: a counted repeat whose expansion would exceed the program size runs on counter instructions. A thread is
// a program counter with the values of all counters, so a state is that pair; the closure keeps one thread per state, and every
// state that enters a set is one step, which bounds time and memory by the step ceiling. The machines are the XSD match and
// the XPath search of the plain automaton, in the order of the pattern; the backtracking machine keeps the counters in slots.
public sealed partial class RegexProgram
{
    // The bounds of one counted repeat; Exit is the program counter after the loop.
    [StructLayout(LayoutKind.Auto)]
    private readonly struct CounterInfo
    {
        public CounterInfo(int min, int max, int exit, bool lazy)
        {
            Min = min;
            Max = max;
            Exit = exit;
            Lazy = lazy;
        }

        public int Min { get; }

        public int Max { get; }

        public int Exit { get; }

        public bool Lazy { get; }
    }

    // A thread: counter values are never changed in place, a change makes a new array.
    [StructLayout(LayoutKind.Auto)]
    private readonly struct CountedThread
    {
        public CountedThread(int pc, int[] counters, int start)
        {
            Pc = pc;
            Counters = counters;
            Start = start;
        }

        public int Pc { get; }

        public int[] Counters { get; }

        public int Start { get; }
    }

    private sealed class StateComparer : IEqualityComparer<CountedThread>
    {
        public static readonly StateComparer Instance = new();

        public bool Equals(CountedThread x, CountedThread y) =>
            x.Pc == y.Pc && x.Counters.AsSpan().SequenceEqual(y.Counters);

        public int GetHashCode(CountedThread obj)
        {
            unchecked
            {
                var hash = obj.Pc;
                foreach (var value in obj.Counters)
                {
                    hash = (hash * 31) + value;
                }

                return hash;
            }
        }
    }

    // The threads in the order of the pattern, one per (program counter, counters) state.
    private sealed class CountedSet
    {
        private readonly HashSet<CountedThread> _seen = new(StateComparer.Instance);

        public List<CountedThread> Threads { get; } = [];

        public void Clear()
        {
            _seen.Clear();
            Threads.Clear();
        }

        public bool Add(int pc, int[] counters, int start)
        {
            var thread = new CountedThread(pc, counters, start);
            if (!_seen.Add(thread))
            {
                return false;
            }

            Threads.Add(thread);
            return true;
        }
    }

    private static int[] With(int[] counters, int index, int value)
    {
        if (counters[index] == value)
        {
            return counters;
        }

        var copy = (int[])counters.Clone();
        copy[index] = value;
        return copy;
    }

    // The whole-input match of the XSD dialect.
    private RegexMatchResult RunCounted(ReadOnlySpan<char> input, RegexStepLimits limits, out long steps)
    {
        var maxSteps = (limits ?? RegexStepLimits.Default).MaxNfaSteps;
        var zeros = new int[_counters.Length];
        var current = new CountedSet();
        var next = new CountedSet();
        var pending = new Stack<(int Pc, int[] Counters)>();
        steps = 0;
        if (!AddCounted(current, pending, 0, zeros, 0, input, 0, maxSteps, ref steps))
        {
            return RegexMatchResult.Aborted;
        }

        var position = 0;
        while (position < input.Length)
        {
            var codePoint = NextCodePoint(input, ref position);
            next.Clear();
            foreach (var thread in current.Threads)
            {
                if (
                    Accepts(_program[thread.Pc], codePoint)
                    && !AddCounted(
                        next,
                        pending,
                        thread.Pc + 1,
                        thread.Counters,
                        0,
                        input,
                        position,
                        maxSteps,
                        ref steps
                    )
                )
                {
                    return RegexMatchResult.Aborted;
                }
            }

            (current, next) = (next, current);
            if (current.Threads.Count == 0)
            {
                return RegexMatchResult.NoMatch;
            }
        }

        foreach (var thread in current.Threads)
        {
            if (_program[thread.Pc].Opcode == Opcode.Match)
            {
                return RegexMatchResult.Match;
            }
        }

        return RegexMatchResult.NoMatch;
    }

    // The search of the XPath dialect, as Simulate does it: a thread that reaches the end cuts every thread of lower priority.
    private RegexMatchResult SimulateCounted(
        ReadOnlySpan<char> input,
        int startIndex,
        long maxSteps,
        out int index,
        out int length,
        out long steps
    )
    {
        var zeros = new int[_counters.Length];
        var current = new CountedSet();
        var next = new CountedSet();
        var pending = new Stack<(int Pc, int[] Counters)>();
        steps = 0;
        index = -1;
        length = 0;
        var matched = false;
        var position = startIndex;
        while (true)
        {
            if (!matched && !AddCounted(current, pending, 0, zeros, position, input, position, maxSteps, ref steps))
            {
                index = -1;
                return RegexMatchResult.Aborted;
            }

            var following = position;
            var codePoint = position < input.Length ? NextCodePoint(input, ref following) : -1;
            next.Clear();
            foreach (var thread in current.Threads)
            {
                if (_program[thread.Pc].Opcode == Opcode.Match)
                {
                    matched = true;
                    index = thread.Start;
                    length = position - index;
                    break;
                }

                if (
                    codePoint >= 0
                    && Accepts(_program[thread.Pc], codePoint)
                    && !AddCounted(
                        next,
                        pending,
                        thread.Pc + 1,
                        thread.Counters,
                        thread.Start,
                        input,
                        following,
                        maxSteps,
                        ref steps
                    )
                )
                {
                    index = -1;
                    return RegexMatchResult.Aborted;
                }
            }

            if (position >= input.Length || (matched && next.Threads.Count == 0))
            {
                return matched ? RegexMatchResult.Match : RegexMatchResult.NoMatch;
            }

            (current, next) = (next, current);
            position = following;
        }
    }

    // Adds a thread and everything it reaches without consuming a character, depth first so that the preferred branch comes
    // first in the set.
    private bool AddCounted(
        CountedSet set,
        Stack<(int Pc, int[] Counters)> pending,
        int pc,
        int[] counters,
        int start,
        ReadOnlySpan<char> input,
        int position,
        long maxSteps,
        ref long steps
    )
    {
        pending.Push((pc, counters));
        while (pending.Count > 0)
        {
            (pc, counters) = pending.Pop();
            if (!set.Add(pc, counters, start))
            {
                continue;
            }

            if (steps >= maxSteps)
            {
                pending.Clear();
                return false;
            }

            steps++;
            var instruction = _program[pc];
            switch (instruction.Opcode)
            {
                case Opcode.Split:
                    pending.Push((instruction.B, counters));
                    pending.Push((instruction.A, counters));
                    break;
                case Opcode.Jump:
                    pending.Push((instruction.A, counters));
                    break;
                case Opcode.AssertStart when StartHolds(input, position, instruction.A != 0):
                case Opcode.AssertEnd when EndHolds(input, position, instruction.A != 0):
                case Opcode.Word when WordHolds(input, position, instruction):
                    pending.Push((pc + 1, counters));
                    break;
                case Opcode.CounterInit:
                    pending.Push((pc + 1, With(counters, instruction.A, 0)));
                    break;
                case Opcode.CounterNext:
                    var info = _counters[instruction.A];
                    var count = counters[instruction.A];
                    var counted = info.Max == RegexNode.Unbounded && count >= info.Min ? count : count + 1;
                    pending.Push((pc + 1, With(counters, instruction.A, counted)));
                    break;
                case Opcode.CounterTest:
                    PushCounterTest(pending, pc, counters, instruction.A);
                    break;
                default:
                    break;
            }
        }

        return true;
    }

    // Below the minimum only the body; at the maximum only the exit, which resets the counter so that equal states merge;
    // between them both, the preferred one on top of the stack.
    private void PushCounterTest(Stack<(int Pc, int[] Counters)> pending, int pc, int[] counters, int counter)
    {
        var info = _counters[counter];
        var count = counters[counter];
        if (count < info.Min)
        {
            pending.Push((pc + 1, counters));
            return;
        }

        var exit = (info.Exit, With(counters, counter, 0));
        if (info.Max != RegexNode.Unbounded && count >= info.Max)
        {
            pending.Push(exit);
        }
        else if (info.Lazy)
        {
            pending.Push((pc + 1, counters));
            pending.Push(exit);
        }
        else
        {
            pending.Push(exit);
            pending.Push((pc + 1, counters));
        }
    }
}
