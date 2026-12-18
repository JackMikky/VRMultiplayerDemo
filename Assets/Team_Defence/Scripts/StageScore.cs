using System;

public sealed class StageScore
{
    private const double MaxSuspectCaptureScore = 1000;
    private const int WeaponRecoveryScore = 300;
    private const int VipSafetyScore = 3000;

    public double SuspectPoints { get; private set; }
    public int WeaponPoints { get; private set; }
    public double BombPoints { get; private set; }
    public int VipPoints { get; private set; }
    public double DeductedPoints { get; private set; }
    public double Points => Math.Max(0, SuspectPoints + WeaponPoints + BombPoints + VipPoints - DeductedPoints);

    public void AddSuspectCapture(double elapsedSeconds) =>
        SuspectPoints += PositivePoints(MaxSuspectCaptureScore - elapsedSeconds);

    public void AddWeaponRecovery() => WeaponPoints += WeaponRecoveryScore;
    public void AddBombDefuse(double remainingSeconds) => BombPoints += PositivePoints(remainingSeconds);
    public void AwardVipSafety() => VipPoints = VipSafetyScore;

    public void Deduct(double points)
    {
        if (points < 0 || double.IsNaN(points) || double.IsInfinity(points))
        {
            throw new ArgumentOutOfRangeException(nameof(points), "The deduction must be finite and non-negative.");
        }

        DeductedPoints += Math.Min(points, Points);
    }

    public void Reset()
    {
        SuspectPoints = 0;
        WeaponPoints = 0;
        BombPoints = 0;
        VipPoints = 0;
        DeductedPoints = 0;
    }

    private static double PositivePoints(double points) => points > 0 ? points : 0;
}
