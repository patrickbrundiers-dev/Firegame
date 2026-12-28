using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Dispatch;
using FireCommand.Core;
using FireCommand.Domain.Incidents;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    public sealed class EmergencyRoomTests
    {
        private const double Step = 1;

        [Test]
        public void FullRoom_LetsAmbulancesWait_UntilAPlaceIsFree()
        {
            var room = new EmergencyRoom(new SeededRandom(1));
            var full = new List<string>();
            room.Full += full.Add;
            for (int i = 0; i < EmergencyRoom.Places; i++)
                Assert.That(SecondsToHandOver(room, $"rtw-{i}", severe: false), Is.LessThan(15));
            Assert.That(room.FreePlaces, Is.Zero);

            Assert.That(room.HandOver("late", new Patient(false)), Is.False);
            Assert.That(room.IsWaiting("late"), Is.True);
            Assert.That(SecondsToHandOver(room, "late", severe: false), Is.GreaterThan(60).And.LessThan(200));
            Assert.That(room.IsWaiting("late"), Is.False);
            Assert.That(full, Is.EqualTo(new[] { "late" }), "Gemeldet wird nur einmal");
        }

        [Test]
        public void SeverePatient_GoesStraightIn()
        {
            var room = new EmergencyRoom(new SeededRandom(1));
            for (int i = 0; i < EmergencyRoom.Places; i++)
                SecondsToHandOver(room, $"rtw-{i}", severe: false);
            Assert.That(SecondsToHandOver(room, "urgent", severe: true), Is.LessThan(15));
        }

        [Test]
        public void SomeAmbulances_AreCleaned_AndAreFreeAgain()
        {
            var room = new EmergencyRoom(new SeededRandom(3));
            var cleaned = new List<string>();
            room.CleaningStarted += cleaned.Add;
            for (int i = 0; i < 100; i++)
                SecondsToHandOver(room, $"rtw-{i}", severe: true);
            Assert.That(cleaned.Count, Is.InRange(10, 32));

            string last = cleaned.Last();
            for (int i = 0; i < 61; i++)
                room.Tick(Step);
            Assert.That(room.IsCleaning(last), Is.False);
            Assert.That(room.SecondsToClean(last), Is.Zero);
        }

        private static double SecondsToHandOver(EmergencyRoom room, string id, bool severe)
        {
            var patient = new Patient(severe);
            for (double seconds = 0; seconds < 1000; seconds += Step)
            {
                if (room.HandOver(id, patient))
                    return seconds;
                room.Tick(Step);
            }

            return double.PositiveInfinity;
        }
    }
}
