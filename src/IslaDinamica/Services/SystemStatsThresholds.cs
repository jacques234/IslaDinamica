namespace IslaDinamica.Services;

public static class SystemStatsThresholds
{
    public const double ElevatedPercent = 70;
    public const double CriticalPercent = 90;

    public static SystemLoadLevel FromPercent(double percent)
    {
        if (double.IsNaN(percent) || percent < 0)
        {
            return SystemLoadLevel.Normal;
        }

        if (percent >= CriticalPercent)
        {
            return SystemLoadLevel.Critical;
        }

        if (percent >= ElevatedPercent)
        {
            return SystemLoadLevel.Elevated;
        }

        return SystemLoadLevel.Normal;
    }

    public static SystemLoadLevel Worst(params SystemLoadLevel[] levels)
    {
        var worst = SystemLoadLevel.Normal;
        foreach (var level in levels)
        {
            if (level > worst)
            {
                worst = level;
            }
        }

        return worst;
    }
}
