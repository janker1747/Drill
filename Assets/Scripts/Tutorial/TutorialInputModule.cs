using UnityEngine.EventSystems;
using UnityEngine.UI;

// Submit still goes through the real button, including its interactability checks.
public sealed class TutorialInputModule : StandaloneInputModule
{
    public override void Process()
    {
        var lesson = FirstRunTutorial.InputLesson;
        if (lesson == null) { base.Process(); return; }

        var loading = lesson.LoadingWindow;
        if (loading != null)
        {
            var focus = eventSystem.currentSelectedGameObject;
            if (focus == null || !focus.activeInHierarchy || !loading.ContainsControl(focus.transform))
                eventSystem.SetSelectedGameObject(loading.DefaultControl.gameObject);
            base.Process();
            return;
        }

        var target = lesson.InputTarget;
        var button = target != null ? target.GetComponent<Button>() : null;
        var selected = button != null && button.isActiveAndEnabled && button.IsInteractable() ? button.gameObject : null;
        eventSystem.SetSelectedGameObject(selected);
        if (selected == null) { base.Process(); return; }

        var navigation = button.navigation;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        try { base.Process(); }
        finally { if (button != null) button.navigation = navigation; }
    }
}
