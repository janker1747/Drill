using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>The hub field notebook. Replays are reconstructed from the first observed event.</summary>
public sealed class FieldJournalView : MonoBehaviour
{
    private static readonly Color Paper=new Color32(224,231,219,255), Amber=new Color32(255,191,102,255);
    private static readonly Color Ink=new Color32(46,56,52,255), Rust=new Color32(127,68,38,255);
    private RockEconomy economy;
    private HubController hub;
    private TMP_FontAsset font;
    private RectTransform opener,shade,book,stage,copy;
    private FieldNotebookGraphic cover;
    private RectTransform diaryLeaf, diaryTipPanel, sectionMarker;
    private TMP_Text dockTitle,dockUnread,counter,title,ingredients,description,nextHint,state,replayResult;
    private Button hintButton;
    private RectTransform leaf,oldLeaf,binding,foldEdge;
    private RectTransform turnWindow;
    private NotebookPageTurn turningPage;
    private CanvasGroup leafVisibility;
    private Image turnShadow;
    private RectTransform[] liveParts,oldParts;
    private Button closeButton, previousPage, nextPage;
    private TMP_Text folio;
    private TMP_Text diaryChapter, diaryTitle, diaryRule, diaryTipHeading, diaryTip;
    private TMP_Text bookTitle, findingsTabLabel, diaryTabLabel;
    private Button findingsTab, diaryTab;
    private float turnTime;
    private int turnDirection;
    private bool pageViewed;
    private const float TurnDuration=.62f;
    private readonly Image[] rocks=new Image[10];
    private Image iconA,iconB,stream,accent;
    private Sprite[] lava,charge,shield,steam,auger,fire,blast,gold,experience,speed,repair;
    private int page;
    private readonly List<FieldDiary.Entry> diaryPages=new();
    private int diaryPage;
    private bool diaryOpen;
    private float age;
    private CanvasGroup hubGroup;
    private FieldFinding Entry=>FieldFinding.All[page];
    private RockProgression Profile=>economy.Progression;
    public bool IsOpen=>shade!=null&&shade.gameObject.activeSelf;
    internal RectTransform DockButton=>opener;
    private static string L(string ru,string en)=>DrillLanguage.Choose(ru,en);

    internal void Initialize(RockEconomy bank,HubController dock,TMP_FontAsset face)
    {
        economy=bank;hub=dock;font=face;hubGroup=GetComponent<CanvasGroup>();
        var launch=ButtonAt(transform,"Open field journal",Vector2.zero,new Vector2(132,44),Open,out dockTitle,FieldNotebookGraphic.Part.Journal);
        dockTitle.fontSizeMax=16;dockTitle.fontSizeMin=13;
        dockTitle.textWrappingMode=TextWrappingModes.NoWrap;
        dockTitle.rectTransform.anchoredPosition=Vector2.right*11;
        dockTitle.rectTransform.sizeDelta=new Vector2(94,32);
        opener=(RectTransform)launch.transform;
        var unread=RectAt(opener,"Unread discoveries",new Vector2(opener.rect.xMax+14,8),new Vector2(37,25));
        Draw(unread,FieldNotebookGraphic.Part.Unread).raycastTarget=false;
        dockUnread=TextAt(unread,"Count",Vector2.zero,new Vector2(32,22),15,TextAlignmentOptions.Center);
        dockUnread.color=WorkstationPalette.Cream;
        launch.targetGraphic.raycastPadding=new Vector4(0,0,-34,0);
        RefreshDock();
        DrillLanguage.Changed+=LanguageChanged;
    }
    private void OnDestroy()=>DrillLanguage.Changed-=LanguageChanged;
    private void LanguageChanged(){if(economy==null)return;RefreshDock();if(IsOpen){FinishTurn();Display();}}
    private void OnDisable(){if(IsOpen)Close();}
    internal void RefreshDock()
    {
        if(dockTitle==null||economy?.Progression==null)return;
        int fresh=0;
        foreach(var entry in FieldFinding.All)
        {
            var record=Profile.Finding(entry.Id);
            if(record!=null&&record.unlocked&&!record.seen)fresh++;
        }
        foreach(var entry in FieldDiary.Entries)
            if(Profile.IsDiaryEntryUnread(entry.Id))fresh++;
        dockTitle.text=L("Журнал","Journal");
        dockUnread.text=fresh>0?"+"+fresh:"";
        dockUnread.transform.parent.gameObject.SetActive(fresh>0);
    }
    private void Open()
    {
        if(economy?.Progression==null||!hub.IsDocked||hub.IsLaunching||FirstRunTutorial.InputLesson!=null)return;
        if(shade==null)Build();
        RefreshDiaryPages();
        int unreadDiary=diaryPages.FindIndex(entry=>Profile.IsDiaryEntryUnread(entry.Id));
        if(unreadDiary>=0){diaryOpen=true;diaryPage=unreadDiary;}
        for(int i=0;i<FieldFinding.All.Length;i++)
        {
            var r=Profile.Finding(FieldFinding.All[i].Id);
            if(r!=null&&r.unlocked&&!r.seen)
            {
                page=i;
                if(unreadDiary<0)diaryOpen=false;
                break;
            }
        }
        shade.SetAsLastSibling();shade.gameObject.SetActive(true);
        hubGroup.interactable=false;
        EventSystem.current?.SetSelectedGameObject(closeButton.gameObject);
        Layout();Display();
    }
    public void Close()
    {
        if(!IsOpen)return;
        ResetTurn();
        shade.gameObject.SetActive(false);hubGroup.interactable=true;
        if(isActiveAndEnabled)EventSystem.current?.SetSelectedGameObject(opener.gameObject);
        RefreshDock();
    }
    private static RectTransform RectAt(Transform parent,string name,Vector2 at,Vector2 size)
    {
        var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        r.SetParent(parent,false);MenuViewport.Pin(r,Vector2.one*.5f,Vector2.one*.5f,at,size);return r;
    }
    private TMP_Text TextAt(Transform parent,string name,Vector2 at,Vector2 size,float pt,TextAlignmentOptions align)
    {
        var r=RectAt(parent,name,at,size);
        var t=r.gameObject.AddComponent<TextMeshProUGUI>();if(font!=null)t.font=font;
        t.fontSize=pt;t.enableAutoSizing=true;t.fontSizeMax=pt;t.fontSizeMin=pt*.78f;
        t.alignment=align;t.color=Paper;t.raycastTarget=false;return t;
    }
    private Button ButtonAt(Transform parent,string name,Vector2 at,Vector2 size,UnityEngine.Events.UnityAction click,out TMP_Text text,
        FieldNotebookGraphic.Part? style=null)
    {
        var r=RectAt(parent,name,at,size);
        Graphic face=style.HasValue?Draw(r,style.Value):r.gameObject.AddComponent<HubPanelGraphic>();
        var b=r.gameObject.AddComponent<Button>();b.targetGraphic=face;b.onClick.AddListener(click);
        if(style.HasValue)
        {
            var colors=b.colors;
            colors.highlightedColor=new Color(1,.96f,.83f);
            colors.selectedColor=new Color(1,.96f,.83f);
            colors.pressedColor=new Color(.76f,.77f,.71f);
            colors.fadeDuration=.08f;b.colors=colors;
        }
        text=TextAt(r,"Caption",Vector2.zero,size-new Vector2(12,6),18,TextAlignmentOptions.Center);
        return b;
    }
    private static void ExpandTouchArea(Button button)
    {
        var face=button.targetGraphic;
        var size=face.rectTransform.sizeDelta;
        const float minimum=64;
        float x=Mathf.Min(0,(size.x-minimum)*.5f);
        float y=Mathf.Min(0,(size.y-minimum)*.5f);
        face.raycastPadding=new Vector4(x,y,x,y);
    }
    private static Image Art(Transform parent,string name,Vector2 at,float size)
    {
        var image=RectAt(parent,name,at,Vector2.one*size).gameObject.AddComponent<Image>();
        image.preserveAspect=true;image.raycastTarget=false;image.enabled=false;return image;
    }
    private static FieldNotebookGraphic Draw(RectTransform rect,FieldNotebookGraphic.Part part)
    {
        var graphic=rect.gameObject.AddComponent<FieldNotebookGraphic>();graphic.part=part;return graphic;
    }
    private TMP_Text prev,next;
    private RectTransform header,footer;
    private void Build()
    {
        shade=RectAt(transform,"Field journal",Vector2.zero,Vector2.zero);
        shade.anchorMin=Vector2.zero;shade.anchorMax=Vector2.one;shade.offsetMin=shade.offsetMax=Vector2.zero;
        shade.gameObject.AddComponent<Image>().color=WorkstationPalette.Scrim;
        shade.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups=true;
        book=RectAt(shade,"Notebook",Vector2.zero,new Vector2(440,580));
        cover=Draw(book,FieldNotebookGraphic.Part.Cover);
        book.gameObject.AddComponent<FieldJournalSwipe>().journal=this;
        leaf=RectAt(book,"Paper",Vector2.zero,Vector2.one);leaf.pivot=new Vector2(.5f,1);
        Draw(leaf,FieldNotebookGraphic.Part.Leaf);
        leafVisibility=leaf.gameObject.AddComponent<CanvasGroup>();
        header=RectAt(leaf,"Heading",Vector2.zero,new Vector2(396,50));
        title=TextAt(header,"Entry title",new Vector2(-43,0),new Vector2(310,46),29,TextAlignmentOptions.Left);
        title.color=Ink;title.fontStyle=FontStyles.Bold;
        folio=TextAt(header,"Folio",new Vector2(158,0),new Vector2(80,35),17,TextAlignmentOptions.Right);
        folio.color=Rust;
        stage=RectAt(leaf,"Field sample",Vector2.zero,new Vector2(396,218));
        Draw(stage,FieldNotebookGraphic.Part.Sample);
        stream=Art(stage,"Lava",Vector2.zero,1);
        for(int i=0;i<rocks.Length;i++)rocks[i]=Art(stage,"Rock "+i,Vector2.zero,38);
        accent=Art(stage,"Reaction",Vector2.zero,52);
        iconA=Art(stage,"First ingredient",Vector2.left*46,60);
        iconB=Art(stage,"Second ingredient",Vector2.right*46,60);
        replayResult=TextAt(stage,"Observed gain",new Vector2(0,-65),new Vector2(234,34),22,TextAlignmentOptions.Center);
        replayResult.color=Amber;
        copy=RectAt(leaf,"Notes",Vector2.zero,new Vector2(390,194));
        state=TextAt(copy,"Observation",new Vector2(0,78),new Vector2(386,26),16,TextAlignmentOptions.Left);
        state.color=Rust;state.fontStyle=FontStyles.Bold;
        ingredients=TextAt(copy,"Ingredients",new Vector2(0,45),new Vector2(386,38),22,TextAlignmentOptions.Left);
        description=TextAt(copy,"Result",new Vector2(0,-5),new Vector2(386,61),19,TextAlignmentOptions.Left);
        ingredients.color=description.color=Ink;ingredients.fontStyle=FontStyles.Bold;
        hintButton=ButtonAt(copy,"Next experiment",new Vector2(0,-73),new Vector2(390,68),FollowHint,out nextHint,FieldNotebookGraphic.Part.Note);
        nextHint.color=Ink;
        BuildDiary();
        oldLeaf=Instantiate(leaf,book,false);oldLeaf.name="Turning paper";
        var inert=oldLeaf.GetComponent<CanvasGroup>();inert.interactable=false;inert.blocksRaycasts=false;
        liveParts=leaf.GetComponentsInChildren<RectTransform>(true);
        oldParts=oldLeaf.GetComponentsInChildren<RectTransform>(true);
        oldLeaf.gameObject.SetActive(false);
        foldEdge=RectAt(book,"Page shadow",Vector2.zero,Vector2.one);
        turnShadow=foldEdge.gameObject.AddComponent<Image>();turnShadow.raycastTarget=false;
        foldEdge.gameObject.SetActive(false);
        turnWindow=RectAt(book,"Page turn viewport",Vector2.zero,Vector2.one);
        turnWindow.gameObject.AddComponent<RectMask2D>();
        var sheet=RectAt(turnWindow,"Curved sheet",Vector2.zero,Vector2.one);
        sheet.pivot=new Vector2(.5f,1);
        turningPage=sheet.gameObject.AddComponent<NotebookPageTurn>();turningPage.raycastTarget=false;
        turnWindow.gameObject.SetActive(false);
        binding=RectAt(book,"Wire binding",Vector2.zero,Vector2.one);
        Draw(binding,FieldNotebookGraphic.Part.Binding).raycastTarget=false;
        bookTitle=TextAt(book,"Journal title",Vector2.zero,new Vector2(220,36),22,TextAlignmentOptions.Left);
        bookTitle.color=WorkstationPalette.Cream;
        var tabSize=new Vector2(164,42);
        findingsTab=ButtonAt(book,"Findings tab",Vector2.zero,tabSize,()=>SelectSection(false),out findingsTabLabel);
        diaryTab=ButtonAt(book,"Diary tab",Vector2.zero,tabSize,()=>SelectSection(true),out diaryTabLabel);
        foreach(var tab in new[]{findingsTab,diaryTab})
        {
            tab.GetComponent<HubPanelGraphic>().WorkstationTheme=true;
            ExpandTouchArea(tab);
            var colors=tab.colors;
            colors.selectedColor=new Color(.89f,.96f,1);
            colors.pressedColor=new Color(.75f,.75f,.75f);
            tab.colors=colors;
        }
        sectionMarker=RectAt(book,"Selected section",Vector2.zero,new Vector2(34,3));
        var marker=sectionMarker.gameObject.AddComponent<Image>();
        marker.color=WorkstationPalette.Orange;
        marker.raycastTarget=false;
        closeButton=ButtonAt(book,"Close notebook",Vector2.zero,new Vector2(48,48),Close,out _,FieldNotebookGraphic.Part.Close);
        ExpandTouchArea(closeButton);
        footer=RectAt(book,"Pages",Vector2.zero,new Vector2(400,42));
        previousPage=ButtonAt(footer,"Previous",new Vector2(-141,0),new Vector2(112,42),()=>Browse(-1),out prev,FieldNotebookGraphic.Part.Tab);
        nextPage=ButtonAt(footer,"Next",new Vector2(141,0),new Vector2(112,42),()=>Browse(1),out next,FieldNotebookGraphic.Part.Tab);
        ExpandTouchArea(previousPage);
        ExpandTouchArea(nextPage);
        prev.transform.parent.GetComponent<FieldNotebookGraphic>().arrowDirection=-1;
        next.transform.parent.GetComponent<FieldNotebookGraphic>().arrowDirection=1;
        prev.color=next.color=Ink;
        prev.fontSizeMax=next.fontSizeMax=16;
        prev.rectTransform.anchoredPosition=Vector2.right*9;next.rectTransform.anchoredPosition=Vector2.left*9;
        prev.rectTransform.sizeDelta=next.rectTransform.sizeDelta=new Vector2(74,30);
        counter=TextAt(footer,"Progress",Vector2.zero,new Vector2(166,36),16,TextAlignmentOptions.Center);
        lava=Resources.LoadAll<Sprite>("Effects/LavaSpill");Array.Sort(lava,(a,b)=>string.CompareOrdinal(a.name,b.name));
        var clips=Resources.LoadAll<Sprite>("Effects/RigActions");
        charge=Clip(clips,"Cell_");shield=Clip(clips,"Shock_");steam=Clip(clips,"Halo_");
        auger=Clip(clips,"Bit_");fire=Clip(clips,"Fire_");speed=Clip(clips,"Trail_");
        var feedback=Resources.LoadAll<Sprite>("Effects/RunItemFeedback");
        blast=Clip(feedback,"Blast_");gold=Clip(feedback,"Coins_");experience=Clip(feedback,"Experience_");repair=Clip(feedback,"Repair_");
    }
    private void BuildDiary()
    {
        diaryLeaf=RectAt(leaf,"Diary page",Vector2.zero,Vector2.one);
        diaryChapter=TextAt(diaryLeaf,"Topic",Vector2.zero,Vector2.one,16,TextAlignmentOptions.TopLeft);
        diaryChapter.color=Rust;
        diaryTitle=TextAt(diaryLeaf,"Title",Vector2.zero,Vector2.one,27,TextAlignmentOptions.TopLeft);
        diaryTitle.color=Ink;
        diaryTitle.fontStyle=FontStyles.Bold;
        diaryRule=DiaryParagraph(diaryLeaf,"Rule",20);
        diaryTipPanel=RectAt(diaryLeaf,"Tip",Vector2.zero,Vector2.one);
        Draw(diaryTipPanel,FieldNotebookGraphic.Part.Note).raycastTarget=false;
        diaryTipHeading=TextAt(diaryTipPanel,"Heading",Vector2.zero,Vector2.one,16,TextAlignmentOptions.TopLeft);
        diaryTipHeading.color=Rust;
        diaryTipHeading.fontStyle=FontStyles.Bold;
        diaryTip=DiaryParagraph(diaryTipPanel,"Text",19);
    }

    private TMP_Text DiaryParagraph(RectTransform parent,string name,float size)
    {
        var body=TextAt(parent,name,Vector2.zero,Vector2.one,size,TextAlignmentOptions.TopLeft);
        body.color=Ink;
        body.lineSpacing=8;
        return body;
    }

    private void SelectSection(bool diary)
    {
        if(diaryOpen==diary)return;
        FinishTurn();
        diaryOpen=diary;
        Display();
    }
    private void RefreshDiaryPages()
    {
        DiaryEntryId current=diaryPages.Count>0?diaryPages[diaryPage].Id:default;
        diaryPages.Clear();
        diaryPage=0;
        foreach(var entry in FieldDiary.Entries)
        {
            if(!Profile.HasDiaryEntry(entry.Id))continue;
            if(entry.Id==current)diaryPage=diaryPages.Count;
            diaryPages.Add(entry);
        }
    }
    private static Sprite[] Clip(Sprite[] all,string prefix)
    {
        var clip=Array.FindAll(all,s=>s.name.StartsWith(prefix,StringComparison.Ordinal));
        Array.Sort(clip,(a,b)=>string.CompareOrdinal(a.name,b.name));return clip;
    }
    private ArtifactDefinition Item(int n)
    {
        var a=economy.Artifacts;
        if(a!=null)for(int i=0;i<a.Count;i++){var item=a.Get(i);if(item!=null&&item.ItemNumber==n)return item;}
        return null;
    }
    private Sprite Rock(int id,int variant)
    {
        var sprites=economy.Catalog.Find(id)?.RockSprites;
        return sprites!=null&&sprites.Length>0?sprites[Mathf.Clamp(variant,0,sprites.Length-1)]:null;
    }
    private Sprite IngredientIcon(int id)=>id<0?Rock(-id,0):Item(id)?.Icon;
    private string IngredientName(int id)=>id<0?economy.Catalog.Find(-id)?.DisplayName:Item(id)?.DisplayName;
    private static void Set(Image image,Sprite sprite){image.sprite=sprite;image.enabled=sprite!=null;}
    private bool Available(FieldFinding e)=>e.Requires==0||Profile.Discovered(e.Requires)||Profile.Discovered(e.Id);
    internal void Browse(int delta)
    {
        if(!IsOpen || turnDirection!=0 || delta==0)return;
        if(diaryOpen)
        {
            int count=diaryPages.Count;
            if(count>1)TurnTo((diaryPage+delta+count)%count,delta);
            return;
        }
        int target=page;
        do{target=(target+delta+FieldFinding.All.Length)%FieldFinding.All.Length;}while(!Available(FieldFinding.All[target]));
        TurnTo(target,delta);
    }
    private int Suggestion()
    {
        if(!Profile.Discovered(Entry.Id))return -1;
        for(int i=0;i<FieldFinding.All.Length;i++)
            if(FieldFinding.All[i].Requires==Entry.Id&&!Profile.Discovered(FieldFinding.All[i].Id))return i;
        return -1;
    }
    private void FollowHint(){int n=Suggestion();if(n>=0)TurnTo(n,1);}
    private void TurnTo(int target,int direction)
    {
        if(turnDirection!=0 || target==(diaryOpen?diaryPage:page))return;
        oldLeaf.gameObject.SetActive(true);
        // Reuse a non-interactive facsimile of the outgoing page, including its exact replay frame.
        for(int i=1;i<liveParts.Length;i++)
        {
            var a=liveParts[i];var b=oldParts[i];
            b.gameObject.SetActive(a.gameObject.activeSelf);
            b.anchoredPosition=a.anchoredPosition;b.sizeDelta=a.sizeDelta;b.localScale=a.localScale;b.localRotation=a.localRotation;
            if(a.TryGetComponent<TMP_Text>(out var label))
            {
                var duplicate=b.GetComponent<TMP_Text>();duplicate.text=label.text;duplicate.enabled=label.enabled;
            }
            if(a.TryGetComponent<Image>(out var sprite))
            {
                var duplicate=b.GetComponent<Image>();
                duplicate.sprite=sprite.sprite;duplicate.color=sprite.color;duplicate.enabled=sprite.enabled;
            }
        }
        oldLeaf.sizeDelta=leaf.sizeDelta;oldLeaf.anchoredPosition=leaf.anchoredPosition;
        if(direction>0)turningPage.Capture(oldLeaf);
        turnDirection=direction;turnTime=0;
        if(diaryOpen)diaryPage=target;
        else page=target;
        Display(false);
        if(direction<0)turningPage.Capture(leaf);
        oldLeaf.gameObject.SetActive(direction<0);
        leafVisibility.alpha=direction<0?0:1;
        turnWindow.gameObject.SetActive(true);foldEdge.gameObject.SetActive(true);PoseTurn();
    }
    private void PoseTurn()
    {
        float progress=Mathf.Clamp01(turnTime/TurnDuration);
        float phase=turnDirection>0?progress:1-progress;
        turningPage.Pose(phase);
        float lift=Mathf.Sin(phase*Mathf.PI);
        float reach=Mathf.Clamp01(Mathf.Cos(phase*Mathf.PI*.85f));
        foldEdge.sizeDelta=new Vector2(leaf.sizeDelta.x,leaf.sizeDelta.y*reach);
        foldEdge.anchoredPosition=leaf.anchoredPosition+Vector2.down*foldEdge.sizeDelta.y*.5f;
        turnShadow.color=new Color(.12f,.09f,.05f,.20f*lift);
    }
    private void ResetTurn()
    {
        turnDirection=0;leafVisibility.alpha=1;
        oldLeaf.gameObject.SetActive(false);foldEdge.gameObject.SetActive(false);turnWindow.gameObject.SetActive(false);
    }
    private void FinishTurn()
    {
        if(turnDirection==0)return;
        ResetTurn();MarkViewed();
    }
    private void MarkViewed()
    {
        if(pageViewed)return;
        pageViewed=true;
        if(diaryOpen)
        {
            if(diaryPages.Count>0)Profile.ReadDiaryEntry(diaryPages[diaryPage].Id);
            RefreshDock();
            return;
        }
        Profile.ViewFinding(Entry.Id,!Profile.Discovered(Entry.Id));
        int suggestion=Suggestion();
        if(suggestion>=0)Profile.ViewFinding(FieldFinding.All[suggestion].Id,true);
        RefreshDock();
    }
    private void Display(bool mark=true)
    {
        pageViewed=false;
        bookTitle.text=dockTitle.text;
        prev.text=L("Назад","Back");next.text=L("Дальше","Next");
        findingsTabLabel.text=L("Находки","Findings");
        diaryTabLabel.text=L("Дневник","Diary");
        findingsTab.GetComponent<HubPanelGraphic>().Style=diaryOpen?HubPanelGraphic.PanelStyle.Panel:HubPanelGraphic.PanelStyle.Selected;
        diaryTab.GetComponent<HubPanelGraphic>().Style=diaryOpen?HubPanelGraphic.PanelStyle.Selected:HubPanelGraphic.PanelStyle.Panel;
        previousPage.interactable=nextPage.interactable=!diaryOpen||diaryPages.Count>1;
        header.gameObject.SetActive(!diaryOpen);
        stage.gameObject.SetActive(!diaryOpen);
        copy.gameObject.SetActive(!diaryOpen);
        diaryLeaf.gameObject.SetActive(diaryOpen);
        if(diaryOpen)
        {
            bool empty=diaryPages.Count==0;
            diaryTipPanel.gameObject.SetActive(!empty);
            if(empty)
            {
                diaryChapter.text="";
                diaryTitle.text=L("Дневник пока пуст","The diary is empty");
                diaryRule.text=L("Записи появятся здесь, когда ты столкнёшься с новыми механиками в забеге или при подготовке к нему.",
                    "Entries appear when you encounter new mechanics during a descent or while preparing for one.");
                counter.text=L("Нет записей","No entries");
                return;
            }
            var note=diaryPages[diaryPage];
            diaryChapter.text=note.Chapter;
            diaryTitle.text=note.Title;
            diaryTipHeading.text=L("На заметку","Field tip");
            diaryRule.text=note.Rule;
            diaryTip.text=note.Tip;
            counter.text=L("Запись ","Entry ")+(diaryPage+1)+" / "+diaryPages.Count;
            if(mark)MarkViewed();
            return;
        }
        var e=Entry;bool found=Profile.Discovered(e.Id);
        folio.text=(page+1).ToString("00")+" / "+FieldFinding.All.Length;
        title.text=found?e.Title:L("Гипотеза","Hypothesis");
        ingredients.text=IngredientName(e.Item)+(e.Partner==0?"":"  +  "+IngredientName(e.Partner));
        var moment=found?Profile.Finding(e.Id).first:null;
        state.text=found?L("ПЕРВОЕ НАБЛЮДЕНИЕ","FIRST OBSERVATION")+"  ·  "+Mathf.RoundToInt(moment.depth)+L(" м"," m"):L("ПРЕДСТОИТ ПРОВЕРИТЬ","TO INVESTIGATE");
        description.text=found?e.Effect:e.Hint;
        int suggestion=Suggestion();hintButton.gameObject.SetActive(suggestion>=0);
        if(suggestion>=0)
        {
            var target=FieldFinding.All[suggestion];nextHint.text=target.Hint+"  ›";
        }
        int count=0;foreach(var entry in FieldFinding.All)if(Profile.Discovered(entry.Id))count++;
        counter.text=L("Находки ","Findings ")+count+" / "+FieldFinding.All.Length;
        Set(iconA,IngredientIcon(e.Item));Set(iconB,e.Partner==0?null:IngredientIcon(e.Partner));
        iconA.rectTransform.anchoredPosition=e.Partner==0?Vector2.zero:Vector2.left*46;
        iconB.rectTransform.anchoredPosition=Vector2.right*46;
        accent.rectTransform.localRotation=Quaternion.identity;
        for(int i=0;i<rocks.Length;i++)
        {
            if(moment?.rocks!=null && i<moment.rocks.Length)
                Set(rocks[i],Rock(moment.rocks[i].type,moment.rocks[i].variant));
            else rocks[i].enabled=false;
        }
        replayResult.text=found?Outcome(e.Id,moment.result):"";
        replayResult.enabled=false;
        stream.enabled=accent.enabled=false;age=0;
        if(found)Animate(moment);
        if(mark)MarkViewed();
    }
    private void LateUpdate()
    {
        if(opener==null)return;
        Layout();
        if(!IsOpen)return;
        if(!hub.IsDocked||Input.GetKeyDown(KeyCode.Escape)){Close();return;}
        if(turnDirection!=0)
        {
            turnTime+=Time.unscaledDeltaTime;
            if(turnTime>=TurnDuration)FinishTurn();else PoseTurn();
            return;
        }
        if(diaryOpen||!Profile.Discovered(Entry.Id))return;
        age=(age+Time.unscaledDeltaTime)%2.3f;Animate(Profile.Finding(Entry.Id).first);
    }
    private void Layout()
    {
        var safe=MenuViewport.SafeRect((RectTransform)transform);
        float scale=Mathf.Max(.01f,Mathf.Min(safe.width/460f,safe.height/650f));
        opener.anchoredPosition=safe.min+new Vector2((opener.sizeDelta.x*.5f+6)*scale,safe.height-29*scale);
        opener.localScale=Vector3.one*scale;
        if(!IsOpen)return;
        bool wide=safe.width>safe.height*1.25f;
        var dimensions=wide?new Vector2(880,430):new Vector2(464,726);
        if(turnDirection!=0 && book.sizeDelta!=dimensions)FinishTurn();
        MenuViewport.Fit(book,MenuViewport.Inset(safe,8),dimensions);
        float top=dimensions.y*.5f;
        float paperBottom=wide?60:130;
        cover.SetPaperBottom(paperBottom);
        leaf.sizeDelta=new Vector2(dimensions.x-32,dimensions.y-66-paperBottom);
        leaf.anchoredPosition=Vector2.up*(top-66);
        turnWindow.sizeDelta=leaf.sizeDelta;
        turnWindow.anchoredPosition=leaf.anchoredPosition+Vector2.down*leaf.sizeDelta.y*.5f;
        turningPage.rectTransform.sizeDelta=leaf.sizeDelta;
        turningPage.rectTransform.anchoredPosition=Vector2.up*leaf.sizeDelta.y*.5f;
        binding.sizeDelta=new Vector2(dimensions.x-100,30);
        binding.anchoredPosition=new Vector2(-12,leaf.anchoredPosition.y+3);
        bookTitle.rectTransform.anchoredPosition=new Vector2(-dimensions.x*.5f+138,top-26);
        ((RectTransform)closeButton.transform).anchoredPosition=dimensions*.5f-new Vector2(29,27);
        float tabY=-top+31;
        float sectionX=wide?-215:0;
        const float tabOffset=88;
        ((RectTransform)findingsTab.transform).anchoredPosition=new Vector2(sectionX-tabOffset,tabY);
        ((RectTransform)diaryTab.transform).anchoredPosition=new Vector2(sectionX+tabOffset,tabY);
        sectionMarker.anchoredPosition=new Vector2(sectionX+(diaryOpen?tabOffset:-tabOffset),tabY-16);
        header.anchoredPosition=new Vector2(wide?-205:0,leaf.sizeDelta.y*.5f-38);
        footer.anchoredPosition=new Vector2(wide?215:0,wide?tabY:tabY+68);
        stage.anchoredPosition=wide?new Vector2(-205,-31):new Vector2(0,leaf.sizeDelta.y*.5f-176);
        copy.anchoredPosition=wide?new Vector2(205,-18):new Vector2(0,-leaf.sizeDelta.y*.5f+130);
        LayoutDiary(wide);
    }
    private void LayoutDiary(bool wide)
    {
        diaryLeaf.sizeDelta=leaf.sizeDelta;
        float top=diaryLeaf.rect.yMax, left=diaryLeaf.rect.xMin+28;
        float width=diaryLeaf.rect.width-56;
        PlaceFromTop(diaryChapter.rectTransform,left,top-20,width,24);
        PlaceFromTop(diaryTitle.rectTransform,left,top-46,width,60);

        float ruleWidth=wide?width*.53f:width;
        float bodyTop=top-(wide?96:108);
        PlaceFromTop(diaryRule.rectTransform,left,bodyTop,ruleWidth,188);

        const float gap=24, padding=14;
        float tipLeft=wide?left+ruleWidth+gap:left-padding;
        float tipTop=wide?bodyTop+padding:bodyTop-205;
        float tipWidth=wide?width-ruleWidth-gap:width+padding*2;
        float tipHeight=wide?174:154;
        PlaceFromTop(diaryTipPanel,tipLeft,tipTop,tipWidth,tipHeight);
        PlaceFromTop(diaryTipHeading.rectTransform,-tipWidth*.5f+padding,tipHeight*.5f-12,tipWidth-padding*2,22);
        PlaceFromTop(diaryTip.rectTransform,-tipWidth*.5f+padding,tipHeight*.5f-40,tipWidth-padding*2,tipHeight-52);
    }

    private static void PlaceFromTop(RectTransform rect,float left,float top,float width,float height)
    {
        rect.sizeDelta=new Vector2(width,height);
        rect.anchoredPosition=new Vector2(left+width*.5f,top-height*.5f);
    }
    private void Animate(FindingMoment m)
    {
        if(Entry.Item!=35 && Entry.Id!=FindingId.ShieldStone && Entry.Id!=FindingId.ColdStart)
        {
            AnimateObservation(m);
            return;
        }
        const float cell=46;
        bool flowing=Entry.Item==35;
        bool shieldReplay=Entry.Id==FindingId.ShieldStone;
        iconA.enabled=!flowing&&iconA.sprite!=null;iconB.enabled=!flowing&&!shieldReplay&&iconB.sprite!=null;
        Vector2 dir=m.direction==Vector2Int.zero?Vector2.down:(Vector2)m.direction;
        Vector2 origin=flowing?-dir*(cell*1.5f):Vector2.zero;
        Vector2 reaction=Vector2.zero;
        int count=m.rocks!=null?Mathf.Min(m.rocks.Length,rocks.Length):0;
        for(int i=0;i<count;i++)
        {
            var sample=m.rocks[i];Vector2 offset=new Vector2(sample.x,sample.y);
            bool side=Mathf.Abs(Vector2.Dot(offset,new Vector2(-dir.y,dir.x)))>.5f;
            var r=rocks[i];float t=age-.28f-Mathf.Max(0,Vector2.Dot(offset,dir))*.10f-(side?.12f:0);
            if(flowing&&side)reaction=origin+(offset-Vector2.Dot(offset,new Vector2(-dir.y,dir.x))*new Vector2(-dir.y,dir.x))*cell;
            if(!flowing && !shieldReplay){r.enabled=false;continue;}
            r.rectTransform.anchoredPosition=shieldReplay?Vector2.right*46:origin+offset*cell;
            float heat=Mathf.Clamp01(t/.18f);
            r.color=Color.Lerp(Color.white,side||shieldReplay?new Color(.65f,.90f,1):new Color(1,.58f,.23f),heat);
            float shrink=sample.after==0?1-heat:1;r.rectTransform.localScale=Vector3.one*shrink;
        }
        float elapsed=age-.28f;
        stream.enabled=flowing&&elapsed>=0&&elapsed<1.4f&&lava.Length>0;
        if(stream.enabled)
        {
            var sprite=lava[Mathf.Min(lava.Length-1,(int)(elapsed*20))];stream.sprite=sprite;
            stream.rectTransform.sizeDelta=sprite.rect.size/sprite.pixelsPerUnit*cell;
            stream.rectTransform.anchoredPosition=origin+dir*((sprite.rect.height*.5f-sprite.pivot.y)/sprite.pixelsPerUnit*cell);
            stream.rectTransform.localRotation=Quaternion.Euler(0,0,Vector2.SignedAngle(Vector2.up,dir));
        }
        bool power=Entry.Id==FindingId.PowderLava;
        stream.color=power?new Color(1,.85f,.67f):Color.white;
        bool vapor=Entry.Id==FindingId.Steam;
        var clip=vapor?steam:Entry.Id==FindingId.ShieldStone?shield:charge;
        bool use=vapor||!flowing||Entry.Id==FindingId.HeatRecovery;
        float tFx=age-.64f;accent.enabled=use&&tFx>=0&&tFx<.85f&&clip.Length>0;
        if(accent.enabled)
        {
            accent.sprite=clip[Mathf.Min(clip.Length-1,(int)(tFx/.85f*clip.Length))];
            accent.rectTransform.anchoredPosition=vapor?reaction:flowing?origin:shieldReplay?Vector2.left*46:Vector2.zero;
            accent.color=vapor?new Color(.72f,.92f,1):Color.white;
        }
        replayResult.enabled=replayResult.text.Length>0 && age>=.75f && age<1.96f;
    }

    private static string Outcome(FindingId id,int result)
    {
        switch(id)
        {
            case FindingId.ShieldStone:
            case FindingId.BorrowedShield:return L("Щит на ","Shield for ")+(result/10f).ToString("0.#")+L(" с"," s");
            case FindingId.LongSprint:return L("Разгон на ","Boost for ")+(result/10f).ToString("0.#")+L(" с"," s");
            case FindingId.ColdStart:
            case FindingId.ShieldCircuit:return "+"+result+L(" хода"," moves");
            case FindingId.HeatRecovery:return L("+1 ход","+1 move");
            case FindingId.ServiceCycle:return L("Ремонт · +1 ход","Repair · +1 move");
            case FindingId.DoubleShield:return L("Заряды щита ×","Shield charges ×")+result;
            case FindingId.ShieldStudy:return L("Базовый опыт +","Base XP +")+result;
            case FindingId.GoldReserve:return L("Золотые заряды ×","Gold charges ×")+result;
            case FindingId.HotAuger:return L("Повторный урон ","Follow-up damage ")+result;
            case FindingId.CrossBlast:return L("Целей по диагонали · ","Diagonal hits · ")+result;
            default:return "";
        }
    }

    private void AnimateObservation(FindingMoment moment)
    {
        var id=Entry.Id;
        bool area=id==FindingId.CrossBlast, drill=id==FindingId.HotAuger;
        Vector2 direction=moment.direction==Vector2Int.zero?Vector2.down:(Vector2)moment.direction;
        Vector2 target=drill?direction*43:Vector2.right*68;
        iconA.enabled=!area && !drill && iconA.sprite!=null;
        iconB.enabled=iconA.enabled && Entry.Partner>0 && iconB.sprite!=null;
        iconB.rectTransform.anchoredPosition=new Vector2(-4,34);
        for(int i=0;i<moment.rocks.Length && i<rocks.Length;i++)
        {
            var sample=moment.rocks[i];var image=rocks[i];
            Vector2 offset=new Vector2(sample.x,sample.y);
            image.rectTransform.anchoredPosition=area?offset*43:target;
            float contact=area?.32f+offset.magnitude*.18f:drill?.85f:.46f;
            float progress=Mathf.Clamp01((age-contact)/.2f);
            image.rectTransform.localScale=Vector3.one*(sample.after==0?1-progress:1);
            image.color=Color.Lerp(Color.white,drill||area?Amber:new Color(.72f,.92f,1),progress);
        }
        Sprite[] frames;
        float start=.48f,end=1.38f;
        Vector2 from=target,to=iconA.rectTransform.anchoredPosition;
        switch(id)
        {
            case FindingId.CrossBlast: frames=blast;from=to=Vector2.zero;start=.25f;end=.85f;break;
            case FindingId.HotAuger:
                if(age<.72f){frames=auger;from=-target;to=target;start=.12f;end=.72f;}
                else {frames=fire;from=to=target;start=.84f;end=1.25f;}
                break;
            case FindingId.GoldReserve:frames=gold;break;
            case FindingId.ShieldStudy:frames=experience;break;
            case FindingId.ServiceCycle:frames=repair;break;
            case FindingId.LongSprint:frames=speed;break;
            case FindingId.ShieldCircuit:frames=charge;break;
            default:frames=shield;break;
        }
        float phase=(age-start)/(end-start);
        accent.enabled=phase>=0 && phase<1 && frames.Length>0;
        if(accent.enabled)
        {
            accent.sprite=frames[Mathf.Min(frames.Length-1,(int)(phase*frames.Length))];
            accent.rectTransform.anchoredPosition=Vector2.Lerp(from,to,phase);
            accent.rectTransform.localRotation=drill && frames==auger?Quaternion.Euler(0,0,Vector2.SignedAngle(Vector2.up,direction)):Quaternion.identity;
            accent.color=Color.white;
        }
        replayResult.enabled=age>=1.1f && age<2.1f;
    }
}

internal sealed class FieldJournalSwipe : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    internal FieldJournalView journal;
    public void OnBeginDrag(PointerEventData e){e.eligibleForClick=false;}
    public void OnDrag(PointerEventData e){}
    public void OnEndDrag(PointerEventData e)
    {
        var rect=(RectTransform)transform;
        if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,e.pressPosition,e.pressEventCamera,out var start) ||
           !RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,e.position,e.pressEventCamera,out var end))return;
        var delta=end-start;
        if(Mathf.Abs(delta.y)>=38 && Mathf.Abs(delta.y)>Mathf.Abs(delta.x)*1.2f)journal.Browse(delta.y>0?1:-1);
    }
}
