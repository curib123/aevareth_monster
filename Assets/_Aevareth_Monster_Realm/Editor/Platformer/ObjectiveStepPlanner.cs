using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;

namespace Aevareth.Editor
{
    /// <summary>One authored site an objective step can use. X is the course-local horizontal position.</summary>
    public readonly struct StepSite
    {
        public readonly string Id;
        public readonly ObjectiveStepKind Kind;
        public readonly float X;

        public StepSite(string id, ObjectiveStepKind kind, float x) { Id = id; Kind = kind; X = x; }
    }

    public readonly struct PlannedStep
    {
        public readonly StepSite Site;
        public readonly bool Backward;
        public readonly float Leg;

        public PlannedStep(StepSite site, bool backward, float leg) { Site = site; Backward = backward; Leg = leg; }
    }

    /// <summary>
    /// Turns the Game Balance objective curve into an ordered route over a course's authored sites. The route reaches the
    /// Guardian evenly but doubles back now and then, so the guide arrow flips between right and left instead of walking one way.
    /// Pure, so tests drive it without a scene.
    /// </summary>
    public static class ObjectiveStepPlanner
    {
        /// <summary>A site this far behind arrival (or less) is not "behind the hub".</summary>
        public const float HubSlack = 2f;
        public const float TurnSlack = 3f;
        /// <summary>On a strip, doubling back aims for this share of the leg budget behind the player, and never for less than the minimum.</summary>
        public const float BackShare = .3f, MaxBackShare = .6f, MinBackUnits = 15f;

        /// <summary>Kinds of the steps before the Guardian: the repeating pattern, cut to the step count.</summary>
        public static ObjectiveStepKind[] Kinds(int steps, ObjectiveStepKind[] pattern)
        {
            if (steps < 2) throw new ArgumentOutOfRangeException(nameof(steps), "A world needs its Guardian and at least one step.");
            if (pattern == null || pattern.Length == 0) throw new ArgumentException("Game Balance needs at least one objective step kind.");
            return Enumerable.Range(0, steps - 1).Select(index => pattern[index % pattern.Length]).ToArray();
        }

        /// <summary>
        /// Which steps double back. The share is rounded and each back step sits in the middle of an equal run of steps, so a
        /// larger world neither opens nor ends on one (the Guardian leg stays short); the first world's two steps are forward, then back.
        /// </summary>
        public static bool[] Backward(int count, int percent, bool early = false)
        {
            int back = Math.Min(count, (int)Math.Round(count * Math.Max(0, Math.Min(100, percent)) / 100.0, MidpointRounding.AwayFromZero));
            var result = new bool[count];
            // A trip into the wing from the far end of the road is the longest walk there is, so a wing's steps come early.
            int first = early && count > 2 ? 1 : 0, span = early ? Math.Max(2, (int)Math.Ceiling(count * .6)) - first : count;
            for (int run = 0; run < back; run++) result[first + (int)((run + .5) * span / back)] = true;
            return result;
        }

        /// <summary>
        /// Picks one site per step. Step i is due that far along the road to the Guardian: going on takes the site nearest its
        /// due point; doubling back takes the nearest site in the wing behind arrival, or on a strip one about a third of a leg
        /// behind the player. A site inside the leg budget in the wanted direction wins, then one inside it the other way, then
        /// the nearest over budget. The last step also needs a site within the leg budget of the Guardian whenever one exists.
        /// Fails when a kind has no site left. <paramref name="allowed"/> can reserve early steps for chosen sites.
        /// </summary>
        public static PlannedStep[] Plan(ObjectiveStepKind[] kinds, bool[] backward, IReadOnlyList<StepSite> sites,
            float hubX, bool hasWing, float maxLeg, float guardianX, Func<int, StepSite, bool> allowed = null)
        {
            if (kinds == null || backward == null || kinds.Length != backward.Length) throw new ArgumentException("Each step needs a direction.");
            var unused = (sites ?? Array.Empty<StepSite>()).OrderBy(site => site.X).ThenBy(site => site.Id, StringComparer.Ordinal).ToList();
            var plan = new PlannedStep[kinds.Length];
            float position = hubX;
            for (int index = 0; index < kinds.Length; index++)
            {
                float from = position;
                float due = hubX + (guardianX - hubX) * (index + 1) / (kinds.Length + 1);
                bool wantBack = backward[index];
                int step = index;
                var ofKind = unused.Where(site => site.Kind == kinds[step] && (allowed == null || allowed(step, site))).ToList();
                if (ofKind.Count == 0) throw new InvalidOperationException("No " + kinds[index] + " site is left for step " + (index + 1) + ".");

                // A turn back along a strip is only worth it for a short walk; a wing trip may use the whole leg budget.
                bool inside(float leg, bool back) => leg <= (back && !hasWing ? MaxBackShare * maxLeg : maxLeg);

                // Lower is better: wanted direction inside the budget, the other way inside it, then a site that is neither
                // ahead nor behind (inside the slack, or too close to count as a turn), then anything over the budget.
                (int Tier, float Metric) Rank(StepSite site)
                {
                    float leg = Math.Abs(site.X - from);
                    bool back = hasWing ? site.X < hubX - HubSlack : site.X < from - Math.Max(TurnSlack, MinBackUnits);
                    bool on = (!hasWing || site.X >= hubX - HubSlack) && site.X > from + TurnSlack;
                    if (!back && !on) return (inside(leg, false) ? 2 : 4, leg);
                    bool within = inside(leg, back);
                    if (!within) return (back == wantBack ? 3 : 4, leg);
                    return (back == wantBack ? 0 : 1, back ? (hasWing ? leg : Math.Abs(leg - BackShare * maxLeg)) : Math.Abs(site.X - due));
                }

                // The walk from the last step to the Guardian counts too: a site that leaves more than the budget ranks after every other.
                bool last = index == kinds.Length - 1;
                (int Tier, float Metric) Score(StepSite site)
                {
                    var (tier, metric) = Rank(site);
                    return (last && Math.Abs(guardianX - site.X) > maxLeg ? tier + 10 : tier, metric);
                }
                var chosen = ofKind.OrderBy(site => Score(site).Tier).ThenBy(site => Score(site).Metric)
                    .ThenBy(site => site.Id, StringComparer.Ordinal).First();
                plan[index] = new PlannedStep(chosen, chosen.X < from, Math.Abs(chosen.X - from));
                position = chosen.X;
                unused.Remove(chosen);
            }
            return plan;
        }

        /// <summary>(kind, behind arrival) pairs a course must have sites for. Behind-arrival sites only count when the course has a wing.</summary>
        public static IEnumerable<(ObjectiveStepKind Kind, bool Wing, int Count)> Needs(ObjectiveStepKind[] kinds, bool[] backward, bool hasWing) =>
            kinds.Select((kind, index) => (kind, wing: hasWing && backward[index]))
                .GroupBy(item => item).Select(group => (group.Key.kind, group.Key.wing, group.Count()));
    }
}
