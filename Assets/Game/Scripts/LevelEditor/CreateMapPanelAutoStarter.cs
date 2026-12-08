using UnityEngine;

public class CreateMapPanelAutoStarter : MonoBehaviour
{
    public LevelEditorController editorController;
    public LevelEditorUI editorUI;

    private void OnEnable()
    {
        if (editorController != null && !editorController.gameObject.activeSelf)
        {
            editorController.gameObject.SetActive(true);
            editorController.enabled = true;
        }

        if (editorUI != null && editorController != null && !editorController.isPlayTesting)
        {
            editorUI.EnsureEditorReadyOnPanelOpen();
        }
    }
}