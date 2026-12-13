using System;
using System.Collections.Generic;

namespace Lithium.Core
{
    // Sets an engine value, puts it back later, and notices if another mod writes to it too.
    public sealed class ValueOverride<T>
    {
        public const int ConflictLimit = 3;

        private readonly Func<T> read;
        private readonly Action<T> write;
        private T original;
        private T applied;
        private int externalWrites;

        public ValueOverride(Func<T> read, Action<T> write)
        {
            this.read = read;
            this.write = write;
        }

        public bool IsHeld { get; private set; }

        // someone else really wants this value, stop fighting
        public bool InConflict => externalWrites >= ConflictLimit;

        public void Hold(T value)
        {
            if (!IsHeld)
            {
                original = read();
                IsHeld = true;
            }

            write(value);
            // engine might clamp it
            applied = read();
        }

        public void Maintain()
        {
            if (!IsHeld)
                return;

            T current = read();
            if (Same(current, applied))
                return;

            original = current;
            externalWrites++;
            if (!InConflict)
                write(applied);
        }

        public void Release()
        {
            if (!IsHeld)
                return;

            IsHeld = false;
            // leave it if someone else changed it
            if (Same(read(), applied))
                write(original);
        }

        public void ForgetConflict() => externalWrites = 0;

        private static bool Same(T a, T b) => EqualityComparer<T>.Default.Equals(a, b);
    }
}
