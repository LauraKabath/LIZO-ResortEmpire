using System;
using System.Collections.Generic;

// One guest leaving the dock: which need of the wave it stands for and when it sets off.
public readonly struct GuestDeparture
{
    public readonly int NeedIndex; // Index into WaveData.needs.
    public readonly int Number;    // 1-based arrival number within that need.
    public readonly double Seconds; // Wave time at which the guest leaves the dock.

    public GuestDeparture(int needIndex, int number, double seconds)
    {
        NeedIndex = needIndex;
        Number = number;
        Seconds = seconds;
    }
}

// Timing for the guests shown walking on the island. A guest is only a picture of one need of
// the wave: it leaves the dock early enough to reach its building at the moment the simulation
// generates that need.
public static class GuestArrivalSchedule
{
    // Wave time of regular arrival number `index` (1-based) out of `total`. Same spacing as WaveSimulation.
    public static double RegularArrivalSeconds(double arrivalDurationSeconds, int index, int total)
    {
        if (total < 1) throw new ArgumentOutOfRangeException(nameof(total));
        if (index < 1 || index > total) throw new ArgumentOutOfRangeException(nameof(index));
        return arrivalDurationSeconds * ((double)index / total);
    }

    // Wave time of Sudden Rush arrival number `index` (1-based). Same spacing as SuddenRushState.
    public static double RushArrivalSeconds(SuddenRushState rush, int index)
    {
        if (rush == null) throw new ArgumentNullException(nameof(rush));
        if (index < 1 || index > rush.units) throw new ArgumentOutOfRangeException(nameof(index));
        return rush.startSeconds + rush.durationSeconds * index / rush.units;
    }

    // When the guest has to leave the dock. Never before `earliestSeconds`: the wave start,
    // or the start of a rush, because its building is not known earlier.
    public static double DepartureSeconds(double arrivalSeconds, double travelSeconds, double earliestSeconds = 0d)
    {
        return Math.Max(earliestSeconds, arrivalSeconds - Math.Max(0d, travelSeconds));
    }

    // Fills `plan` with every regular guest of the wave, in the order they leave the dock.
    // `travelSecondsByNeed` is the walk to each need's building; NaN means there is no route, so
    // that need gets no guests. Guests leave at least `minGapSeconds` apart, so they step off the
    // boat one by one instead of on top of each other. Nobody leaves before `earliestSeconds`,
    // the wave time at which the boat is at the dock.
    public static void PlanRegularDepartures(WaveData wave, IReadOnlyList<double> travelSecondsByNeed,
        double minGapSeconds, List<GuestDeparture> plan, double earliestSeconds = 0d)
    {
        if (wave == null) throw new ArgumentNullException(nameof(wave));
        if (travelSecondsByNeed == null) throw new ArgumentNullException(nameof(travelSecondsByNeed));
        if (plan == null) throw new ArgumentNullException(nameof(plan));

        plan.Clear();
        for (int needIndex = 0; needIndex < wave.needs.Count && needIndex < travelSecondsByNeed.Count; needIndex++)
        {
            double travelSeconds = travelSecondsByNeed[needIndex];
            if (double.IsNaN(travelSeconds)) continue;
            int total = wave.needs[needIndex].RegularDemandTotal;
            for (int number = 1; number <= total; number++)
                plan.Add(new GuestDeparture(needIndex, number, DepartureSeconds(
                    RegularArrivalSeconds(wave.arrivalDurationSeconds, number, total), travelSeconds)));
        }

        plan.Sort(CompareDepartures);
        double earliest = Math.Max(0d, earliestSeconds);
        for (int index = 0; index < plan.Count; index++)
        {
            GuestDeparture guest = plan[index];
            double seconds = Math.Max(guest.Seconds, earliest);
            plan[index] = new GuestDeparture(guest.NeedIndex, guest.Number, seconds);
            earliest = seconds + Math.Max(0d, minGapSeconds);
        }
    }

    // Ties are broken the same way every time, so a loaded save shows the same guests.
    private static int CompareDepartures(GuestDeparture a, GuestDeparture b)
    {
        int byTime = a.Seconds.CompareTo(b.Seconds);
        if (byTime != 0) return byTime;
        int byNeed = a.NeedIndex.CompareTo(b.NeedIndex);
        return byNeed != 0 ? byNeed : a.Number.CompareTo(b.Number);
    }
}
