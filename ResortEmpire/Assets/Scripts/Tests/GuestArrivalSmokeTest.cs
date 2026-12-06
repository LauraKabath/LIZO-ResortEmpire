using System;
using System.Collections.Generic;
using UnityEngine;

/// SCRUM-32: guests shown on the island follow the arrival times of the wave.
/// Run from the component context menu. The Reception serves Rooms over a 90 s wave.
public sealed class GuestArrivalSmokeTest : MonoBehaviour
{
    private const double Tolerance = 1e-9;
    private int passed, failed;

    [ContextMenu("SCRUM-32/Run Guest Arrival Tests")]
    public void RunTests()
    {
        passed = 0;
        failed = 0;
        try
        {
            CheckRegularArrivalsMatchSimulation();
            CheckRushArrivalsMatchSimulation();
            CheckDepartureTimes();
            CheckDeparturePlan();
            CheckInvalidInput();
        }
        catch (Exception exception)
        {
            failed++;
            Debug.LogError("[SCRUM-32] Unexpected test exception: " + exception);
        }
        Debug.Log($"[SCRUM-32] FINAL: {passed} PASSED, {failed} FAILED");
    }

    // 8 Rooms needs in 90 s arrive every 11.25 s, the last one exactly at the end.
    private void CheckRegularArrivalsMatchSimulation()
    {
        var run = new Scenario(8, staffed: true, rush: null);
        run.RunToEnd();
        bool match = run.RegularArrivals.Count == 8;
        for (int index = 1; match && index <= 8; index++)
            match = Math.Abs(run.RegularArrivals[index - 1] -
                             GuestArrivalSchedule.RegularArrivalSeconds(90, index, 8)) < Tolerance;
        Check("Regular guests are scheduled for the same times as the simulated needs", match,
            string.Join(", ", run.RegularArrivals));
    }

    // 6 extra needs from second 45 over 10 s, at an unstaffed Reception so the rush targets it.
    private void CheckRushArrivalsMatchSimulation()
    {
        var rush = new SuddenRushDefinition { startSeconds = 45, units = 6, durationSeconds = 10 };
        var run = new Scenario(8, staffed: false, rush: rush);
        run.RunToEnd();
        SuddenRushState state = run.Simulation.Data.suddenRush;
        bool match = state.started && run.RushArrivals.Count == 6;
        for (int index = 1; match && index <= 6; index++)
            match = Math.Abs(run.RushArrivals[index - 1] -
                             GuestArrivalSchedule.RushArrivalSeconds(state, index)) < Tolerance;
        Check("Sudden Rush guests are scheduled for the same times as the rush needs", match,
            string.Join(", ", run.RushArrivals));

        bool regularUnchanged = run.RegularArrivals.Count == 8;
        for (int index = 1; regularUnchanged && index <= 8; index++)
            regularUnchanged = Math.Abs(run.RegularArrivals[index - 1] -
                                        GuestArrivalSchedule.RegularArrivalSeconds(90, index, 8)) < Tolerance;
        Check("A rush does not move the regular guests", regularUnchanged,
            string.Join(", ", run.RegularArrivals));
    }

    private void CheckDepartureTimes()
    {
        Check("A guest leaves the dock one walk before its need",
            Math.Abs(GuestArrivalSchedule.DepartureSeconds(11.25, 5) - 6.25) < Tolerance);
        Check("A guest cannot leave before the wave starts",
            GuestArrivalSchedule.DepartureSeconds(2, 5) == 0);
        Check("A rush guest cannot leave before the rush starts",
            GuestArrivalSchedule.DepartureSeconds(46, 5, 45) == 45);
        Check("A negative walk time is treated as no walk",
            GuestArrivalSchedule.DepartureSeconds(10, -3) == 10);
    }

    // Rooms (31) and Food (28) of the last wave, with 6 s and 3.75 s walks and guests at least 0.4 s apart.
    private void CheckDeparturePlan()
    {
        const double gap = 0.4;
        ResortData resort = ResortData.CreatePrototypeStart(100, 5, 0);
        var wave = new WaveDefinition { waveNumber = 8, guestCount = 52, rooms = 31, food = 28 };
        var simulation = new WaveSimulation(wave, 90, new[]
        {
            new WaveBuildingService(resort.GetBuilding(BuildingType.Reception), NeedType.Rooms, 3, 12, 0.33),
            new WaveBuildingService(resort.GetBuilding(BuildingType.Restaurant), NeedType.Food, 3, 12, 0.33)
        });
        double[] travel = { 6, 3.75 };
        var plan = new List<GuestDeparture>();
        GuestArrivalSchedule.PlanRegularDepartures(simulation.Data, travel, gap, plan);

        bool inOrder = true, apart = true, neverEarly = true, onTime = true;
        double worstDelay = 0;
        for (int index = 0; index < plan.Count; index++)
        {
            GuestDeparture guest = plan[index];
            int total = simulation.Data.needs[guest.NeedIndex].RegularDemandTotal;
            double arrival = GuestArrivalSchedule.RegularArrivalSeconds(90, guest.Number, total);
            double reached = guest.Seconds + travel[guest.NeedIndex];
            if (index > 0 && guest.Seconds < plan[index - 1].Seconds) inOrder = false;
            if (index > 0 && guest.Seconds - plan[index - 1].Seconds < gap - Tolerance) apart = false;
            if (reached < arrival - Tolerance) neverEarly = false;
            if (arrival >= 15)
            {
                worstDelay = Math.Max(worstDelay, reached - arrival);
                if (reached - arrival > 1) onTime = false;
            }
        }
        Check("Every regular need of the wave gets one guest", plan.Count == 59, "guests: " + plan.Count);
        Check("Guests leave the dock in time order", inOrder);
        Check("Guests step off the boat at least the boarding gap apart", apart);
        Check("No guest reaches a building before its need exists", neverEarly);
        Check("After the first seconds guests arrive within a second of their need", onTime,
            $"worst delay {worstDelay:F2} s");

        // SCRUM-235: the boat reaches the dock 3.5 s into the wave, nobody steps off before that.
        const double boatSeconds = 3.5;
        var withBoat = new List<GuestDeparture>();
        GuestArrivalSchedule.PlanRegularDepartures(simulation.Data, travel, gap, withBoat, boatSeconds);
        bool afterBoat = withBoat.Count == plan.Count, neverSooner = true, laterUnchanged = true, stillApart = true;
        for (int index = 0; index < withBoat.Count && index < plan.Count; index++)
        {
            if (withBoat[index].Seconds < boatSeconds - Tolerance) afterBoat = false;
            if (withBoat[index].Seconds < plan[index].Seconds - Tolerance) neverSooner = false;
            if (index > 0 && withBoat[index].Seconds - withBoat[index - 1].Seconds < gap - Tolerance) stillApart = false;
            if (plan[index].Seconds >= 30 && Math.Abs(withBoat[index].Seconds - plan[index].Seconds) > Tolerance)
                laterUnchanged = false;
        }
        Check("No guest steps off before the boat is at the dock", afterBoat);
        Check("Waiting for the boat never makes a guest leave sooner", neverSooner);
        Check("Guests waiting for the boat still step off one by one", stillApart);
        Check("Guests who leave well after the boat arrived keep their times", laterUnchanged);

        GuestArrivalSchedule.PlanRegularDepartures(simulation.Data, new[] { double.NaN, 3.75 }, gap, plan);
        Check("A need without a route gets no guests",
            plan.Count == 28 && plan.TrueForAll(guest => guest.NeedIndex == 1), "guests: " + plan.Count);
    }

    private void CheckInvalidInput()
    {
        Check("Arrival numbers outside the wave are rejected",
            Throws(() => GuestArrivalSchedule.RegularArrivalSeconds(90, 0, 8)) &&
            Throws(() => GuestArrivalSchedule.RegularArrivalSeconds(90, 9, 8)) &&
            Throws(() => GuestArrivalSchedule.RegularArrivalSeconds(90, 1, 0)) &&
            Throws(() => GuestArrivalSchedule.RushArrivalSeconds(null, 1)) &&
            Throws(() => GuestArrivalSchedule.RushArrivalSeconds(new SuddenRushState { units = 6 }, 7)) &&
            Throws(() => GuestArrivalSchedule.PlanRegularDepartures(null, new double[0], 0.4, new List<GuestDeparture>())));
    }

    private static bool Throws(Action action)
    {
        try { action(); }
        catch (ArgumentException) { return true; }
        return false;
    }

    private void Check(string name, bool ok, string details = null)
    {
        if (ok) { passed++; Debug.Log("[PASS] " + name); }
        else { failed++; Debug.LogError($"[FAIL] {name}{(details == null ? "" : " | " + details)}"); }
    }

    // The Reception serving Rooms over a 90 s wave, ticked like a 10 fps game loop.
    private sealed class Scenario
    {
        public readonly WaveSimulation Simulation;
        public readonly List<double> RegularArrivals = new List<double>();
        public readonly List<double> RushArrivals = new List<double>();

        public Scenario(int rooms, bool staffed, SuddenRushDefinition rush)
        {
            ResortData resort = ResortData.CreatePrototypeStart(100, 5, 0);
            BuildingData reception = resort.GetBuilding(BuildingType.Reception);
            if (!staffed) WorkerAllocation.TryUnassign(resort, reception.assignedWorkerId, out _);
            var wave = new WaveDefinition { waveNumber = 1, guestCount = rooms, rooms = rooms, suddenRush = rush };
            Simulation = new WaveSimulation(wave, 90,
                new[] { new WaveBuildingService(reception, NeedType.Rooms, 3, 12, 0.33) });

            int rushSeen = 0;
            Simulation.NeedGenerated += (need, unit) =>
            {
                bool fromRush = need.rushArrived > rushSeen;
                rushSeen = need.rushArrived;
                (fromRush ? RushArrivals : RegularArrivals).Add(unit.arrivedAtSeconds);
            };
        }

        public void RunToEnd()
        {
            while (!Simulation.Data.isComplete && Simulation.Data.elapsedSeconds < 2000)
                Simulation.Tick(0.1);
        }
    }
}
