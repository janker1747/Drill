using TMPro;
using UnityEngine;

/// <summary>Editable presentation for one encounter. Child transforms remain as authored in its prefab.</summary>
public sealed class RunEncounterView : MonoBehaviour
{
    [Tooltip("Objective groups in gameplay order. Hiding a group also hides its labels and decorations.")]
    [SerializeField] private GameObject[] objectives;
    [SerializeField] private TMP_Text statusLabel;
    [SerializeField] private SpriteRenderer warning, cracks;
    [SerializeField] private Sprite[] crackFrames;
    [Tooltip("Optional breathing animation. Remove a transform to keep its authored scale fixed.")]
    [SerializeField] private Transform[] pulsing;
    private Vector3[] baseScales;
    public TMP_Text StatusLabel=>statusLabel;
    public SpriteRenderer Warning=>warning;
    public SpriteRenderer Cracks=>cracks;
    public Sprite[] CrackFrames=>crackFrames;
    public Color WarningTint {get;private set;}

    private void Awake()
    {
        WarningTint=warning!=null?warning.color:Color.white;
        baseScales=new Vector3[pulsing!=null?pulsing.Length:0];
        for(int i=0;i<baseScales.Length;i++)if(pulsing[i]!=null)baseScales[i]=pulsing[i].localScale;
    }
    public void Animate(float seconds)
    {
        for(int i=0;i<baseScales.Length;i++)if(pulsing[i]!=null)
            pulsing[i].localScale=baseScales[i]*(1f+.045f*Mathf.Sin(seconds*3.5f+i));
    }
    public void HideObjective(int index)
    {
        if(objectives!=null&&index>=0&&index<objectives.Length&&objectives[index]!=null)
            objectives[index].SetActive(false);
    }

    internal void SetObjectiveLabel(int index, string copy)
    {
        if (objectives == null || index < 0 || index >= objectives.Length || objectives[index] == null) return;
        var label = objectives[index].GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = copy;
    }

    internal void NumberObjectives()
    {
        if (objectives == null || statusLabel == null) return;
        for (int i = 0; i < objectives.Length; i++)
        {
            if (objectives[i] == null) continue;
            var label = objectives[i].GetComponentInChildren<TMP_Text>(true);
            if (label == null)
            {
                label = Instantiate(statusLabel, objectives[i].transform, false);
                label.name = "Relay number";
                label.rectTransform.anchoredPosition = new Vector2(0, -.9f);
                label.fontSize *= .8f;
                label.raycastTarget = false;
            }
            label.text = (i + 1).ToString();
        }
    }
}
