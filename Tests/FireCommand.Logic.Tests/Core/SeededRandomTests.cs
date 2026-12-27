using System;
using NUnit.Framework;

namespace FireCommand.Core.Tests
{
    public sealed class SeededRandomTests
    {
        [Test]
        public void KnownSeed_MatchesSplitMix64ReferenceValues()
        {
            var random = new SeededRandom(0);

            Assert.That(random.NextUInt64(), Is.EqualTo(0xE220A8397B1DCDAFUL));
            Assert.That(random.NextUInt64(), Is.EqualTo(0x6E789E6AA1B965F4UL));
        }

        [Test]
        public void SavedState_ContinuesTheSequence()
        {
            var original = new SeededRandom(42);
            original.NextUInt64();
            var restored = new SeededRandom(original.State);

            for (int i = 0; i < 100; i++)
                Assert.That(restored.NextUInt64(), Is.EqualTo(original.NextUInt64()));
        }

        [Test]
        public void NextInt_StaysInRange_AndReachesBothEnds()
        {
            var random = new SeededRandom(7);
            bool sawLowest = false, sawHighest = false;

            for (int i = 0; i < 1000; i++)
            {
                int value = random.NextInt(-2, 3);
                Assert.That(value, Is.InRange(-2, 2));
                sawLowest |= value == -2;
                sawHighest |= value == 2;
            }

            Assert.That(sawLowest && sawHighest, Is.True);
        }

        [Test]
        public void NextInt_HandlesFullIntRange()
        {
            var random = new SeededRandom(1);
            for (int i = 0; i < 1000; i++)
                Assert.That(random.NextInt(int.MinValue, int.MaxValue), Is.LessThan(int.MaxValue));
        }

        [Test]
        public void EmptyRange_IsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SeededRandom(1).NextInt(3, 3));
        }
    }
}
