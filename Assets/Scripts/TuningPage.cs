using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Frame = RacingSeries.Chassis;
using Package = CarController.PitPackage;

public sealed class TuningPage : MonoBehaviour
{
    public RectTransform sheet;
    public Button back, confirmFrame, primary, race, defaultCard, alternateCard;
    public Button[] frames, slots, parts, packages, replacements;
    public Text stage, funds, frameInfo, installedPackage, compareTitle, description, comparison;
    public Sprite idleSkin, selectedSkin, kitArt, genericPartArt;
    public Image partArt;
    public Text price;
    public GameObject[] featuredRows;
    public Text[] featuredBefore, featuredAfter;
    private CanvasScreenSwitcher menu;
    private MainLobby home;
    private UpgradeShop shop;
    private Frame previewFrame;
    private int selectedPart=2, previewPackage=-1, replace=-1;
    private Button entry;
    private System.Action returnToInventory;
    private static readonly string[] FrameInfo={"通用搭配 · 全部基础属性 100%","出弯与漂移 · 加速 +12%，抓地 +5%，质量 −20%","接触争位 · 质量 +25%，加速 −8%，转向响应 −5%"};
    public static string DescribeFrame(int index) => UiLanguage.Text(FrameInfo[index]);
    private static Text Caption(Button button) => button.GetComponentInChildren<Text>(true);
    private void Highlight(Button button,bool on)
    {
        button.image.sprite=on ? selectedSkin : idleSkin;
    }

    public void Bind(MainLobby lobby, CanvasScreenSwitcher owner, UpgradeShop store)
    {
        home=lobby; menu=owner; shop=store;
        entry = menu.transform.Find("ResultsAndShop/Layout/TuningEntry").GetComponent<Button>();
        entry.onClick.AddListener(()=>{
            returnToInventory=null;previewFrame=RacingSeries.Preparing?RacingSeries.Frame:Frame.Balanced;
            replace=-1;previewPackage=-1;Open();
        });
        for(int i=0;i<frames.Length;i++)
        {
            int index=i;
            frames[i].onClick.AddListener(()=>{previewFrame=(Frame)index;Refresh();});
            packages[i].onClick.AddListener(()=>{previewPackage=index;Refresh();});
            replacements[i].onClick.AddListener(()=>{replace=index;Refresh();});
            slots[i].onClick.AddListener(()=>{
                var part=RacingSeries.Slot(index);
                if(!part && RacingSeries.Preparing)part=RacingSeries.Offers.FirstOrDefault();
                SelectPart(part?System.Array.IndexOf(shop.catalogue,part):0);
            });
        }
        for(int i=0;i<parts.Length;i++){int index=i;parts[i].onClick.AddListener(()=>SelectPart(index));}
        confirmFrame.onClick.AddListener(()=>{RacingSeries.SelectFrame(previewFrame);Refresh();});
        defaultCard.onClick.AddListener(()=>{CanvasScreenSwitcher.CyclePitCard(true);previewPackage=CanvasScreenSwitcher.DefaultPitCard;Refresh();});
        alternateCard.onClick.AddListener(()=>{CanvasScreenSwitcher.CyclePitCard(false);previewPackage=CanvasScreenSwitcher.AlternatePitCard;Refresh();});
        primary.onClick.AddListener(()=>{
            if (!RacingSeries.Preparing)
            {
                RacingSeries.EnsureSeries(home.ShortSeries);
                Refresh();
                return;
            }
            gameObject.SetActive(false);
            shop.OpenForTuning(shop.catalogue[selectedPart],replace,Open);
        });
        race.onClick.AddListener(menu.StartPreparedRace);
        back.onClick.AddListener(Close);
    }

    private void SelectPart(int index){selectedPart=index;previewPackage=-1;replace=-1;Refresh();}
    private void Open(){menu.Show(-1);gameObject.SetActive(true);Refresh();back.Select();}
    public void OpenFromInventory(System.Action onReturn)
    {
        returnToInventory=onReturn;
        previewFrame=RacingSeries.Preparing?RacingSeries.Frame:Frame.Balanced;
        replace=-1;
        previewPackage=-1;
        Open();
    }
    private void Close()
    {
        gameObject.SetActive(false);
        if(returnToInventory!=null)
        {
            var resume=returnToInventory;
            returnToInventory=null;
            resume();
            return;
        }
        menu.Show(2);
        entry.Select();
    }
    private void Update(){if(PcPlayerWindow.BackPressed) Close();}
    private void OnEnable()=>Fit();
    private void OnRectTransformDimensionsChange()=>Fit();
    private void Fit()
    {
        if(!sheet || !isActiveAndEnabled)return;
        var size=((RectTransform)transform).rect.size;
        if(size.x>0 && size.y>0)sheet.localScale=Vector3.one*Mathf.Min(size.x/sheet.sizeDelta.x,size.y/sheet.sizeDelta.y);
    }
    private void Refresh()
    {
        bool live=RacingSeries.Preparing;
        var frame=live?RacingSeries.Frame:Frame.Balanced;
        var pack=RacingSeries.InstalledPackage;
        var part=shop.catalogue[selectedPart];
        stage.text=live?UiLanguage.Format("第 {0}/{1} 场准备   ·   {2}", RacingSeries.Finished+1, RacingSeries.Length, RacingSeries.CourseName):UiLanguage.Text("车库预览");
        funds.text=live?UiLanguage.Format("赛季资金   {0}", RacingSeries.Funds):UiLanguage.Text("新赛季起始资金   100");
        for(int i=0;i<3;i++){
            Caption(frames[i]).text=UiLanguage.Text(RacingSeries.ChassisNames[i])+(i>=RacingSeries.Unlocked?UiLanguage.Format("\n完赛 {0} 场解锁", i):live && (int)frame==i?UiLanguage.Text("\n已选用"):"");
            Highlight(frames[i],i==(int)previewFrame);
            var installed=RacingSeries.Slot(i);
            Caption(slots[i]).text=UiLanguage.Format("槽位 {0}    ", i+1)+(installed?installed.LocalizedName:UiLanguage.Text("空闲"));
            Highlight(slots[i],previewPackage<0 && part==installed);
            Caption(packages[i]).text=AlderPitStop.PackageName(i);Highlight(packages[i],i==previewPackage);
        }
        for(int i=0;i<parts.Length;i++){
            var p=shop.catalogue[i];
            Caption(parts[i]).text=p.LocalizedName+(live && RacingSeries.Offers.Contains(p)?UiLanguage.Text(" · 本场"):"");
            Highlight(parts[i],previewPackage<0 && selectedPart==i);
        }
        frameInfo.text=DescribeFrame((int)previewFrame);
        bool locked=live && RacingSeries.Finished>0;
        Caption(confirmFrame).text=locked?UiLanguage.Text("本轮底盘已锁定"):live?UiLanguage.Text("确认底盘"):UiLanguage.Text("首场准备时可确认");
        confirmFrame.interactable=live && !locked && (int)previewFrame<RacingSeries.Unlocked && previewFrame!=frame;
        installedPackage.text=UiLanguage.Text("维修换装槽   ·   ")+(pack==Package.None?UiLanguage.Text("空闲"):UiLanguage.Text("已安装 ")+AlderPitStop.PackageName((int)pack-1));
        Caption(defaultCard).text=UiLanguage.Text("默认卡   ")+AlderPitStop.PackageName(CanvasScreenSwitcher.DefaultPitCard);
        Caption(alternateCard).text=UiLanguage.Text("备选卡   ")+AlderPitStop.PackageName(CanvasScreenSwitcher.AlternatePitCard);
        defaultCard.interactable=alternateCard.interactable=live;
        Caption(primary).text=live?UiLanguage.Text("前往本场商店"):UiLanguage.Text("配置本场赛车");
        race.gameObject.SetActive(live);
        var a=RacingSeries.Slot(0);var b=RacingSeries.Slot(1);var c=RacingSeries.Slot(2);
        var current=CarBuildStats.Calculate(frame,pack,a,b,c);
        bool owned=part==a || part==b || part==c;
        bool full=RacingSeries.FreeSlot<0 && !owned && previewPackage<0;
        for(int i=0;i<3;i++){
            replacements[i].gameObject.SetActive(full);
            Highlight(replacements[i],replace==i);
        }
        int target=full?replace:RacingSeries.FreeSlot;
        bool showKit = previewPackage < 0 && part == shop.catalogue[2];
        compareTitle.text=previewPackage>=0?AlderPitStop.PackageName(previewPackage):part.LocalizedName;
        partArt.sprite=showKit?kitArt:genericPartArt;
        price.transform.parent.gameObject.SetActive(previewPackage<0);
        price.text=part.price+UiLanguage.Text(" 资金");
        if(previewPackage>=0){
            description.text=AlderPitStop.PackageEffect(previewPackage)+UiLanguage.Text("。进站施工完成后生效。");
            pack=(Package)(previewPackage+1);
        }else{
            description.text=part.LocalizedDescription;
            if(full && replace<0)description.text+=UiLanguage.Text("  请选择要替换的槽位。");
            if(!owned){if(target==0)a=part;else if(target==1)b=part;else if(target==2)c=part;}
        }
        var next=CarBuildStats.Calculate(previewFrame,pack,a,b,c);
        bool featured = showKit && frame == previewFrame && !full;
        for(int i=0;i<featuredRows.Length;i++) featuredRows[i].SetActive(featured);
        comparison.gameObject.SetActive(!featured);
        description.gameObject.SetActive(!featured);
        if(featured)
        {
            featuredBefore[0].text=Percent(current.Acceleration);
            featuredAfter[0].text=Percent(next.Acceleration);
            featuredBefore[1].text=Percent(current.Mass);
            featuredAfter[1].text=Percent(next.Mass);
            return;
        }
        // Include every affected stat, including a chassis change or replacement.
        string Row(string name,float x,float y) => Mathf.Approximately(x,y) ? "" : name+"    "+Percent(x)+"  →  "+Percent(y)+"    ";
        comparison.text=Row(UiLanguage.Text("加速"),current.Acceleration,next.Acceleration)+Row(UiLanguage.Text("抓地"),current.Grip,next.Grip)+
            Row(UiLanguage.Text("最高速度"),current.Speed,next.Speed)+Row(UiLanguage.Text("质量"),current.Mass,next.Mass)+Row(UiLanguage.Text("转向响应"),current.Steering,next.Steering)+
            Row(UiLanguage.Text("碰撞推力"),current.Impulse,next.Impulse)+
            Row(UiLanguage.Text("氮气速度加成"),current.BoostBonus,next.BoostBonus)+Row(UiLanguage.Text("氮气持续时间"),current.BoostDurationFactor,next.BoostDurationFactor);
        if(current.Quick!=next.Quick) comparison.text+=UiLanguage.Format("停车施工    {0:0.#} 秒 → {1:0.#} 秒",
            current.Service(AlderPitStop.BaseServiceTime), next.Service(AlderPitStop.BaseServiceTime));
    }

    private static string Percent(float value) => Mathf.RoundToInt(value*100)+"%";
}
