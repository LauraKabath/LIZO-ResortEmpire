using System;
using System.Collections.Generic;

// Authored wave counts. Guests are metadata; each need is simulated independently.
[Serializable]
public sealed class WaveDefinition
{
    public int waveNumber;
    public int guestCount;
    public int rooms;
    public int food;
    public int drinks;
    // Used only once the Pool or the Bungalows are owned. Waves before their usual unlock have a
    // (growing) value too, so a building bought early gets guests from the next wave.
    public int relax;
    public int oceanView;
    // Optional mini-event. Leave it out of Waves.json (or set units to 0) for a wave without one.
    public SuddenRushDefinition suddenRush;

    public bool HasSuddenRush => suddenRush != null && suddenRush.IsEnabled;

    public int GetDemand(NeedType need)
    {
        switch (need)
        {
            case NeedType.Rooms: return rooms;
            case NeedType.Food: return food;
            case NeedType.Drinks: return drinks;
            case NeedType.Relax: return relax;
            case NeedType.OceanView: return oceanView;
            default: throw new ArgumentOutOfRangeException(nameof(need));
        }
    }

    private void SetDemand(NeedType need, int value)
    {
        switch (need)
        {
            case NeedType.Rooms: rooms = value; break;
            case NeedType.Food: food = value; break;
            case NeedType.Drinks: drinks = value; break;
            case NeedType.Relax: relax = value; break;
            case NeedType.OceanView: oceanView = value; break;
            default: throw new ArgumentOutOfRangeException(nameof(need));
        }
    }

    // This wave as the first one for `newNeeds`: the other needs stay at the previous wave's numbers,
    // and a new need gets at most half of their average. The authored wave is not changed.
    internal WaveDefinition WithNewNeeds(WaveDefinition previous, ICollection<NeedType> newNeeds,
        ICollection<NeedType> otherNeeds)
    {
        var wave = (WaveDefinition)MemberwiseClone();
        int total = 0;
        foreach (NeedType need in otherNeeds)
        {
            if (previous != null) wave.SetDemand(need, previous.GetDemand(need));
            total += wave.GetDemand(need);
        }

        if (otherNeeds.Count == 0) return wave;
        int limit = Math.Max(1, (int)Math.Round(total / (2d * otherNeeds.Count), MidpointRounding.AwayFromZero));
        foreach (NeedType need in newNeeds)
            wave.SetDemand(need, Math.Min(GetDemand(need), limit));
        return wave;
    }

    public void Validate()
    {
        if (waveNumber < 1 || guestCount < 0 || rooms < 0 || food < 0 ||
            drinks < 0 || relax < 0 || oceanView < 0)
            throw new ArgumentException("Wave numbers must be positive and wave counts cannot be negative.");
        suddenRush?.Validate(waveNumber);
    }
}

// Sudden Rush tuning for one wave. Times are wave time, so pausing moves the event with the wave.
[Serializable]
public sealed class SuddenRushDefinition
{
    public float startSeconds;    // When the rush begins, e.g. 45.
    public int units;             // Extra need units for an unstaffed building, e.g. 6. 0 disables the rush.
    // Extra need units for every Worker already in the building, e.g. 12: 1/2 gets 12, 2/3 gets 24.
    // Left out = same as units.
    public int unitsWithWorker;
    public float durationSeconds; // The extra units arrive evenly over this time, e.g. 10.

    public bool IsEnabled => units > 0;

    public void Validate(int waveNumber)
    {
        if (units < 0 || unitsWithWorker < 0)
            throw new ArgumentException($"Wave {waveNumber}: Sudden Rush units cannot be negative.");
        if (!IsEnabled) return;
        if (float.IsNaN(startSeconds) || float.IsInfinity(startSeconds) || startSeconds < 0f ||
            float.IsNaN(durationSeconds) || float.IsInfinity(durationSeconds) || durationSeconds <= 0f)
            throw new ArgumentException(
                $"Wave {waveNumber}: Sudden Rush needs startSeconds >= 0 and durationSeconds > 0.");
    }
}

[Serializable]
public sealed class WaveRewardSettings
{
    // Coins = completed need units × coins per unit × rating multiplier.
    public int coinsPerNeedUnit;
    public float[] coinMultipliersByRating; // 1★ through 5★, then Perfect.
    public int[] energyByStars; // 1★ through 5★. Perfect uses the 5★ entry.
    public int[] materialsByRating; // 1★ through 5★, then Perfect. Left out = no Materials.
    public int[] reputationByStars; // 1★ through 5★. Perfect uses the 5★ entry. Left out = no Reputation.
    public int resortValueGain;

    internal void Validate()
    {
        if (coinsPerNeedUnit < 0 || resortValueGain < 0 ||
            coinMultipliersByRating == null || coinMultipliersByRating.Length != 6 ||
            Array.Exists(coinMultipliersByRating, value => value < 0 || float.IsNaN(value) || float.IsInfinity(value)) ||
            energyByStars == null || energyByStars.Length != 5 ||
            Array.Exists(energyByStars, value => value < 0))
            throw new ArgumentException("Wave rewards require nonnegative values, six Coin multipliers, and five Energy drops.");
        if (materialsByRating != null &&
            (materialsByRating.Length != 6 || Array.Exists(materialsByRating, value => value < 0)))
            throw new ArgumentException("Wave Materials rewards need six nonnegative values (1★ to 5★, then Perfect).");
        if (reputationByStars != null &&
            (reputationByStars.Length != 5 || Array.Exists(reputationByStars, value => value < 0)))
            throw new ArgumentException("Wave Reputation rewards need five nonnegative values (1★ to 5★).");
    }
}

[Serializable]
public sealed class WaveCatalog
{
    public WaveRewardSettings rewards;
    public WaveDefinition[] waves;

    public void Validate()
    {
        if (waves == null || waves.Length == 0)
            throw new ArgumentException("Configure at least one wave in the wave definitions file.");

        rewards?.Validate();

        var numbers = new HashSet<int>();
        foreach (WaveDefinition wave in waves)
        {
            if (wave == null)
                throw new ArgumentException("A wave definition is missing.");
            wave.Validate();
            if (!numbers.Add(wave.waveNumber))
                throw new ArgumentException($"Duplicate wave number {wave.waveNumber}.");
        }
    }

    public WaveDefinition GetWave(int waveNumber)
    {
        return Array.Find(waves, wave => wave.waveNumber == waveNumber);
    }

    // The wave as it is really played. Reputation decides when a building is bought, so the calm
    // first wave of a new need cannot be written in Waves.json; it is worked out here.
    public WaveDefinition GetWaveWithNewNeeds(int waveNumber, ICollection<NeedType> newNeeds,
        ICollection<NeedType> otherNeeds)
    {
        WaveDefinition wave = GetWave(waveNumber);
        return wave == null || newNeeds.Count == 0
            ? wave
            : wave.WithNewNeeds(GetWave(waveNumber - 1), newNeeds, otherNeeds);
    }
}
