namespace osaki.Game.Core;

public enum Grade
{
    SS,
    S,
    A,
    B,
    C,
    D
}

/// <summary>
/// Combo, accuracy and score accumulation over judgement results.
/// Pure and deterministic: the same judgement sequence always yields the same score.
/// </summary>
public sealed class ScoreProcessor
{
    public const int PerfectBaseScore = 300;
    public const int GoodBaseScore = 100;

    public int Combo { get; private set; }
    public int MaxCombo { get; private set; }
    public int CountPerfect { get; private set; }
    public int CountGood { get; private set; }
    public int CountMiss { get; private set; }
    public long Score { get; private set; }

    public int TotalJudged => CountPerfect + CountGood + CountMiss;

    /// <summary>Accuracy in [0, 1]. Perfect = 1.0, Good = 0.5, Miss = 0.</summary>
    public double Accuracy => TotalJudged == 0 ? 1.0 : (CountPerfect + CountGood * 0.5) / TotalJudged;

    public bool FullCombo => TotalJudged > 0 && CountMiss == 0;

    public Grade Grade
    {
        get
        {
            double acc = Accuracy;
            if (TotalJudged > 0 && CountPerfect == TotalJudged)
                return Grade.SS;
            if (acc >= 0.95) return Grade.S;
            if (acc >= 0.90) return Grade.A;
            if (acc >= 0.80) return Grade.B;
            if (acc >= 0.70) return Grade.C;
            return Grade.D;
        }
    }

    public void Apply(JudgedEvent judged)
    {
        float strength = Math.Clamp(judged.Event.Strength, 0.5f, 2f);

        switch (judged.Judgement)
        {
            case Judgement.Perfect:
                CountPerfect++;
                Combo++;
                Score += (long)Math.Round(PerfectBaseScore * strength * combo_multiplier());
                break;

            case Judgement.Good:
                CountGood++;
                Combo++;
                Score += (long)Math.Round(GoodBaseScore * strength * combo_multiplier());
                break;

            case Judgement.Miss:
                CountMiss++;
                Combo = 0;
                break;
        }

        MaxCombo = Math.Max(MaxCombo, Combo);
    }

    public void ApplyAll(IEnumerable<JudgedEvent> judged)
    {
        foreach (var j in judged)
            Apply(j);
    }

    /// <summary>Combo multiplier: 1.0x growing to 2.0x at 100 combo.</summary>
    private double combo_multiplier() => 1.0 + Math.Min(Combo, 100) * 0.01;
}
