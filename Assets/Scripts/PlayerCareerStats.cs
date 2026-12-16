using UnityEngine;

public static class PlayerCareerStats
{
    private const string Prefix = "Alder.Career.";
    public static int Podiums => PlayerPrefs.GetInt(Prefix + "Podiums");
    public static int BestFinish => PlayerPrefs.GetInt(Prefix + "BestFinish");
    public static float BestLap => PlayerPrefs.GetFloat(Prefix + "BestLap");

    internal static void RecordFinish(int rank)
    {
        if (rank <= 0) return;
        if (rank <= 3) PlayerPrefs.SetInt(Prefix + "Podiums", Podiums + 1);
        if (BestFinish == 0 || rank < BestFinish) PlayerPrefs.SetInt(Prefix + "BestFinish", rank);
    }

    internal static void RecordLap(float seconds)
    {
        if (seconds > 0 && (BestLap == 0 || seconds < BestLap))
            PlayerPrefs.SetFloat(Prefix + "BestLap", seconds);
    }
}
