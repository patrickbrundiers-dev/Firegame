using System.Collections.Generic;
using System.Linq;
using FireCommand.Core;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Tests.Domain
{
    public sealed class ConditionsTests
    {
        [Test]
        public void Weather_ChangesOneStepAtATime_AndReachesEveryKind()
        {
            var weather = new Weather(WeatherKind.Clear, 90, 7);
            var seen = new HashSet<WeatherKind>();
            WeatherKind last = weather.Kind;
            for (int i = 0; i < 400; i++)
            {
                weather.Tick(Weather.SecondsBetweenChanges);
                Assert.That(System.Math.Abs(weather.Kind - last), Is.LessThanOrEqualTo(1));
                Assert.That(weather.Rain, Is.InRange(0, 1));
                Assert.That(weather.PushEast, Is.InRange(-1, 1));
                last = weather.Kind;
                seen.Add(last);
            }

            Assert.That(seen, Has.Count.EqualTo(4));
        }

        [Test]
        public void Rain_ComesSlowly()
        {
            var weather = new Weather(WeatherKind.Storm, 0, 1);
            Assert.That(weather.Grip, Is.EqualTo(0.85).Within(0.001));
            var dry = new Weather(WeatherKind.Clear, 0, 1);
            dry.Tick(1);
            Assert.That(dry.Rain, Is.Zero);
            Assert.That(dry.Grip, Is.EqualTo(1));
        }

        [Test]
        public void Wind_DrivesAnOpenFire_ToOneSide()
        {
            double still = SecondsToSpread(2, 0, 0);
            Assert.That(SecondsToSpread(2, 1, 0), Is.LessThan(still));
            Assert.That(SecondsToSpread(0, 1, 0), Is.GreaterThan(SecondsToSpread(0, 0, 0)));
            Assert.That(SecondsToSpread(2, 0, 1), Is.GreaterThan(still));
        }

        [Test]
        public void Clock_RunsThroughTheNight()
        {
            var conditions = new ShiftConditions(22, WeatherKind.Clear, 0, CityEvent.None, 1);
            Assert.That(conditions.HourAfter(3 * ShiftConditions.SecondsPerHour), Is.EqualTo(1).Within(0.001));
            Assert.That(ShiftConditions.Default.HourAfter(9000), Is.EqualTo(ShiftConditions.DefaultHour));
        }

        [Test]
        public void DutyHours_LeaveOneOfEachKindAtNight()
        {
            Assert.That(DutyHours.IsOnDuty(RescueService.Ambulance1.Id, 3), Is.True);
            Assert.That(DutyHours.IsOnDuty(RescueService.Ambulance2.Id, 3), Is.False);
            Assert.That(DutyHours.IsOnDuty(RescueService.Ambulance2.Id, 7), Is.True);
            Assert.That(DutyHours.IsOnDuty(PoliceService.Patrol2.Id, 21), Is.False);
        }

        [Test]
        public void EveryEvent_Happens_AndFirstShiftIsAnOrdinaryEvening()
        {
            Assert.That(ShiftConditions.Create(0, 5).StartHour, Is.EqualTo(ShiftConditions.DefaultHour));
            Assert.That(Enumerable.Range(0, 300).Select(seed => ShiftConditions.Create(5, (ulong)seed).Event).Distinct().Count(), Is.EqualTo(6));
            Assert.That(Enumerable.Range(0, 100).All(seed => ShiftConditions.Create(1, (ulong)seed).Event == CityEvent.None), Is.True);
        }

        [Test]
        public void Storm_BringsTreesAndFloodedCellars_ButNoFieldFires()
        {
            Assert.That(CountOf(WeatherKind.Storm, IncidentKind.FieldFire), Is.Zero);
            Assert.That(CountOf(WeatherKind.Storm, IncidentKind.FallenTree) + CountOf(WeatherKind.Storm, IncidentKind.FloodedCellar),
                Is.GreaterThan(3 * (CountOf(WeatherKind.Clear, IncidentKind.FallenTree) + CountOf(WeatherKind.Clear, IncidentKind.FloodedCellar))));
        }

        [Test]
        public void Events_BringMoreCalls_NeverTwiceAtOnePlace()
        {
            var festival = new ShiftConditions(13, WeatherKind.Clear, 0, CityEvent.Festival, 3);
            for (ulong seed = 0; seed < 40; seed++)
            {
                IReadOnlyList<PlannedCall> calls = ShiftPlan.Create(8, 2, null, seed, festival);
                Assert.That(calls, Has.Count.GreaterThan(ShiftPlan.Create(8, 2, null, seed).Count));
                Assert.That(calls.Select(call => call.Scenario.SiteId), Is.Unique);
            }
        }

        private static int CountOf(WeatherKind weather, IncidentKind kind) => Enumerable.Range(0, 150)
            .Sum(seed => ShiftPlan.Create(8, 2, null, (ulong)seed, new ShiftConditions(14, weather, 0, CityEvent.None, 1)).Count(call => call.Scenario.Kind == kind));

        private static int SecondsToSpread(int column, double push, double rain)
        {
            var fire = new BuildingFire(1, 3, new SeededRandom(4), isEnclosed: false);
            fire.SetWeather(push, rain);
            fire.Ignite(fire.CellAt(0, 1), 0.8);
            int seconds = 0;
            for (; seconds < 2000 && fire.CellAt(0, column).State == FireCellState.Intact; seconds++)
                fire.Tick(1);
            return seconds;
        }
    }
}
