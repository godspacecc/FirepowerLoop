using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>抽卡 Model 的整局共享次数与单槽替换状态检查。</summary>
    public sealed class SurvivorRefreshTests
    {
        private sealed class Fixture
        {
            public readonly SurvivorRunState Run = new SurvivorRunState(10, 5);
            public readonly SurvivorDraftModel Draft = new SurvivorDraftModel();
        }

        private Fixture State(int budget = 3)
        {
            var fixture = new Fixture();
            fixture.Run.AddExperience(10);
            fixture.Draft.BeginRun(budget);
            fixture.Draft.OfferWeighted(new[] { 1, 2, 3 }, new[] { 1, 1, 1 }, 1, 1);
            return fixture;
        }

        private object Call(SurvivorDraftModel model, string method, params object[] args)
        {
            var info = typeof(SurvivorDraftModel).GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(info, Is.Not.Null, method);
            return info.Invoke(model, args);
        }

        private bool Refresh(SurvivorDraftModel model, int revision, int slot, int[] ids = null, int[] weights = null)
            => (bool)Call(model, "TryRefresh", revision, slot, ids ?? new[] { 1, 2, 3, 4, 5, 6 }, weights ?? new[] { 1, 1, 1, 1, 1, 1 }, 17);

        [Test] public void RefreshChangesOnlyRequestedSlotAndLeavesRunProgressAlone()
        {
            var fixture = State();
            var before = fixture.Draft.Choices;
            int pending = fixture.Run.PendingChoices, level = fixture.Run.Level;
            long experience = fixture.Run.Experience;
            Assert.That(Refresh(fixture.Draft, 0, 1), Is.True);
            var after = fixture.Draft.Choices;
            Assert.That(after[0], Is.EqualTo(before[0]));
            Assert.That(after[2], Is.EqualTo(before[2]));
            Assert.That(after[1], Is.Not.EqualTo(before[1]));
            Assert.That(after.Distinct().Count(), Is.EqualTo(3));
            Assert.That(fixture.Run.PendingChoices, Is.EqualTo(pending));
            Assert.That(fixture.Run.Level, Is.EqualTo(level));
            Assert.That(fixture.Run.Experience, Is.EqualTo(experience));
            Assert.That(fixture.Draft.RemainingRefreshes, Is.EqualTo(2));
            Assert.That(fixture.Draft.ChoiceRevision, Is.EqualTo(1));
            fixture.Run.Advance(2, false);
            Assert.That(fixture.Run.ElapsedSeconds, Is.Zero);
        }

        [Test] public void ThreeRefreshesShareOneBudgetAcrossSlotsAndSelections()
        {
            var fixture = State();
            for (int i = 0; i < 3; i++) Assert.That(Refresh(fixture.Draft, fixture.Draft.ChoiceRevision, i), Is.True);
            Assert.That(fixture.Draft.RemainingRefreshes, Is.Zero);
            Assert.That(Refresh(fixture.Draft, fixture.Draft.ChoiceRevision, 0), Is.False);
            int id = fixture.Draft.Choices[0];
            Assert.That(fixture.Draft.Commit(fixture.Draft.ChoiceRevision, id), Is.True);
            Assert.That(fixture.Run.ConsumePendingChoice(), Is.True);
            fixture.Run.AddExperience(fixture.Run.RequiredExperience);
            fixture.Draft.OfferWeighted(new[] { 1, 2, 3, 4 }, new[] { 1, 1, 1, 1 }, 1, 0);
            Assert.That(fixture.Draft.RemainingRefreshes, Is.Zero);
            Assert.That(State().Draft.RemainingRefreshes, Is.EqualTo(3));
        }

        [Test] public void OldRefreshAndOldSelectionAreRejected()
        {
            var fixture = State();
            Assert.That(Refresh(fixture.Draft, 0, 0), Is.True);
            Assert.That(Refresh(fixture.Draft, 0, 1), Is.False);
            Assert.That(fixture.Draft.Commit(0, 2), Is.False);
            Assert.That(fixture.Draft.RemainingRefreshes, Is.EqualTo(2));
        }

        [Test] public void NoAlternativeDoesNotSpendOrChangeRevision()
        {
            var fixture = State();
            Assert.That(Refresh(fixture.Draft, 0, 1, new[] { 1, 2, 3 }, new[] { 1, 1, 1 }), Is.False);
            Assert.That(fixture.Draft.RemainingRefreshes, Is.EqualTo(3));
            Assert.That(fixture.Draft.ChoiceRevision, Is.Zero);
        }

        [TestCase(-1)] [TestCase(3)] public void InvalidSlotDoesNotSpend(int slot)
        {
            var fixture = State();
            Assert.That(Refresh(fixture.Draft, 0, slot), Is.False);
            Assert.That(fixture.Draft.RemainingRefreshes, Is.EqualTo(3));
        }

        [Test] public void CandidatesRespectPositiveWeightAndDoNotRepeatOtherCards()
        {
            var fixture = State();
            Assert.That(Refresh(fixture.Draft, 0, 0, new[] { 1, 2, 3, 4, 5 }, new[] { 1, 1, 1, 0, 1 }), Is.True);
            Assert.That(fixture.Draft.Choices[0], Is.EqualTo(5));
        }

        [Test] public void UiAvailabilityUsesSameAlternativeRule()
        {
            var fixture = State();
            Assert.That(fixture.Draft.CanRefresh(0, 0, new[] { 1, 2, 3 }, new[] { 1, 1, 1 }), Is.False);
            Assert.That(fixture.Draft.CanRefresh(0, 0, new[] { 1, 2, 3, 4 }, new[] { 1, 1, 1, 1 }), Is.True);
        }
    }
}
