using UnityEngine;

public static class RaceDriverNames
{
    private const string NicknameKey = "Alder.PlayerNickname";
    private static readonly string[] Opponents = { "闪电", "旋风", "疾影" };
    public const int NicknameLimit = 12;

    public static string Nickname => PlayerPrefs.GetString(NicknameKey, "");

    public static void SetNickname(string value) => PlayerPrefs.SetString(NicknameKey, value.Trim());

    public static string Get(int driver)
    {
        if (driver == 0)
        {
            string nickname = Nickname;
            return string.IsNullOrWhiteSpace(nickname) ? UiLanguage.Text("玩家") : nickname;
        }
        return driver <= Opponents.Length ? UiLanguage.Text(Opponents[driver - 1]) : UiLanguage.Format("对手 {0}", driver);
    }
}
