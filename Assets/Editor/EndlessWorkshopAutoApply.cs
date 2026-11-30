// Makes saving the chunk workshop (Assets/Endless/ChunkWorkshop.unity) apply it to the Endless Mode prefabs.
//   - While you edit, Unity's change events tell which chunk each change belongs to (painted tiles, moved enemies,
//     edited settings, added / deleted objects...).
//   - On Ctrl/Cmd+S: just before the scene is written, the changed chunks are measured (length, entry / exit
//     heights, spawn height; checked against the rules); just after, they are saved as prefabs + definitions and
//     the zones are rebuilt. Chunks you didn't touch are left alone, so a save takes a moment, not a rebuild.
//   - If a change can't be traced to one chunk (or after scripts recompile), the next save applies every chunk.
// Nothing happens for any other scene, or in Play Mode.

using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class EndlessWorkshopAutoApply
{
    static readonly HashSet<string> changed = new HashSet<string>();
    static bool allChanged = true;   // unknown after a domain reload: apply everything on the next save
    static bool applying;

    static EndlessWorkshopAutoApply()
    {
        EditorSceneManager.sceneSaving += OnSaving;
        EditorSceneManager.sceneSaved += OnSaved;
        ObjectChangeEvents.changesPublished += OnChanges;
    }

    public static void MarkAllChanged() => allChanged = true;
    public static void MarkChanged(string chunkName) => changed.Add(chunkName);

    static bool IsWorkshop(Scene s) => s.IsValid() && s.path == EndlessChunkBuilder.WorkshopPath;

    static void OnSaving(Scene scene, string path)
    {
        if (applying || path != EndlessChunkBuilder.WorkshopPath || EditorApplication.isPlayingOrWillChangePlaymode) return;
        EndlessChunkBuilder.MeasureBeforeSave(scene, allChanged ? null : changed);
    }

    static void OnSaved(Scene scene)
    {
        if (applying || !IsWorkshop(scene) || EditorApplication.isPlayingOrWillChangePlaymode) return;
        applying = true;
        try { EndlessChunkBuilder.ApplyAfterSave(scene); }
        finally
        {
            applying = false;
            changed.Clear();
            allChanged = false;
        }
    }

    // ------------------------------------------------------------------ which chunks changed
    static void OnChanges(ref ObjectChangeEventStream stream)
    {
        if (EditorApplication.isPlaying) return;
        for (int i = 0; i < stream.length; i++)
        {
            switch (stream.GetEventType(i))
            {
                case ObjectChangeKind.ChangeGameObjectOrComponentProperties:
                    stream.GetChangeGameObjectOrComponentPropertiesEvent(i, out var props);
                    if (IsWorkshop(props.scene)) Mark(props.instanceId);
                    break;
                case ObjectChangeKind.ChangeGameObjectStructure:
                    stream.GetChangeGameObjectStructureEvent(i, out var structure);
                    if (IsWorkshop(structure.scene)) Mark(structure.instanceId);
                    break;
                case ObjectChangeKind.ChangeGameObjectStructureHierarchy:
                    stream.GetChangeGameObjectStructureHierarchyEvent(i, out var hierarchy);
                    if (IsWorkshop(hierarchy.scene)) Mark(hierarchy.instanceId);
                    break;
                case ObjectChangeKind.CreateGameObjectHierarchy:
                    stream.GetCreateGameObjectHierarchyEvent(i, out var created);
                    if (IsWorkshop(created.scene)) Mark(created.instanceId);
                    break;
                case ObjectChangeKind.ChangeGameObjectParent:
                    stream.GetChangeGameObjectParentEvent(i, out var reparent);
                    if (IsWorkshop(reparent.newScene) || IsWorkshop(reparent.previousScene))
                    {
                        Mark(reparent.instanceId);
                        Mark(reparent.previousParentInstanceId);
                    }
                    break;
                case ObjectChangeKind.DestroyGameObjectHierarchy:
                    stream.GetDestroyGameObjectHierarchyEvent(i, out var destroyed);
                    if (IsWorkshop(destroyed.scene)) Mark(destroyed.parentInstanceId);   // the object itself is gone
                    break;
                default:
                    allChanged = true;   // e.g. a whole-scene change: can't tell which chunk
                    break;
            }
        }
    }

    static void Mark(int instanceId)
    {
        var obj = EditorUtility.EntityIdToObject(instanceId);
        Transform t = obj is GameObject go ? go.transform : obj is Component c ? c.transform : null;
        if (!t) return;   // a root-level object outside every chunk (camera, Foxy...) or already gone: nothing to apply
        var chunk = t.GetComponentInParent<EndlessChunk>(true);
        if (chunk) changed.Add(chunk.name);
    }
}
