using UnityEngine;
using UnityEngine.UI;

public sealed class RaceLeaderboardView : MonoBehaviour
{
    [SerializeField] private Image[] rows;
    [SerializeField] private Text[] nicknames;
    [SerializeField] private Sprite idleSkin, playerSkin;

    private static readonly Color PlayerInk = new Color32(255, 217, 114, 255);

    public void SetDriverCount(int count)
    {
        var heading = transform.Find("Heading");
        if (heading) heading.GetComponent<Text>().text = UiLanguage.Text("实时排名");
        for (int i = 0; i < rows.Length; i++)
            rows[i].gameObject.SetActive(i < count);
    }

    public void ShowDriver(int rank, int driver)
    {
        int row = rank - 1;
        if (row >= rows.Length) return;
        bool isPlayer = driver == 0;
        rows[row].sprite = isPlayer ? playerSkin : idleSkin;
        nicknames[row].text = RaceDriverNames.Get(driver);
        nicknames[row].color = isPlayer ? PlayerInk : Color.Lerp(LobbyVehicleSwitcher.RaceColor(driver), Color.white, .30f);
    }
}
