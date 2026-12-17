using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Keep Unity's normal hit testing, including scroll masks and canvas cameras.
public sealed class TutorialGraphicRaycaster : GraphicRaycaster
{
    public override void Raycast(PointerEventData data, List<RaycastResult> results)
    {
        int start = results.Count;
        base.Raycast(data, results);
        var lesson = FirstRunTutorial.InputLesson;
        if (lesson == null) return;
        for (int i = results.Count - 1; i >= start; i--)
            if (!lesson.AcceptsPointer(results[i].gameObject.transform))
                results.RemoveAt(i);
    }
}
