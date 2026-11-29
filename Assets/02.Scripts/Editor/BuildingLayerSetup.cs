using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tools → Map → 건물 레이어 정리.
public static class BuildingLayerSetup
{
    private const string MenuRoot = "Tools/Map/건물 레이어 정리/";
    private const string MeshesRootName = "Meshes";
    private const string ZoneBuildingFolder = "건물";
    private const string NearbyPropFolder = "주변 소품";

    // SceneOrganizer가 구역 밖 건물 묶음에 붙이는 이름 (뒤에 번호가 붙는다)
    private static readonly string[] BuildingGroupNames =
    {
        "집", "성", "오두막", "돌담", "풍차", "물레방아", "망루", "우물"
    };

    // 카메라가 지나가게 Default로 두는 묶음 (다리 · 나무 발판)
    private static readonly string[] CameraPassGroupNames = { "데크" };

    [MenuItem(MenuRoot + "건물을 Environment로")]
    private static void ApplyToBuildings()
    {
        List<Transform> folders = FindBuildingFolders();
        int count = SetLayer(folders, 0, Layers.Environment, "Building Layer");
        Debug.Log($"[건물 레이어 정리] 건물 묶음 {folders.Count}개에서 {count}개 오브젝트를 Environment로 옮겼습니다. 씬을 저장하고 NavMesh를 다시 구워 주세요.");
    }

    [MenuItem(MenuRoot + "건물을 Default로 되돌리기")]
    private static void RevertBuildings()
    {
        List<Transform> folders = FindBuildingFolders();
        int count = SetLayer(folders, Layers.Environment, 0, "Building Layer Revert");
        Debug.Log($"[건물 레이어 정리] 건물 묶음 {folders.Count}개에서 {count}개 오브젝트를 Default로 되돌렸습니다.");
    }

    [MenuItem(MenuRoot + "데크를 Default로 (카메라 통과)")]
    private static void RevertDecks()
    {
        List<Transform> folders = FindRootGroups(CameraPassGroupNames);
        int count = SetLayer(folders, Layers.Environment, 0, "Deck Layer Revert");
        Debug.Log($"[건물 레이어 정리] 데크 묶음 {folders.Count}개에서 {count}개 오브젝트를 Default로 되돌렸습니다. 씬을 저장해 주세요.");
    }

    private static List<Transform> FindBuildingFolders()
    {
        var folders = new List<Transform>();

        foreach (StageZone zone in Object.FindObjectsByType<StageZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            foreach (Transform child in zone.transform)
            {
                if (child.name == ZoneBuildingFolder)
                    folders.Add(child);
            }
        }

        folders.AddRange(FindRootGroups(BuildingGroupNames));
        return folders;
    }

    // Meshes 바로 아래에서 groupNames + 번호 이름의 묶음을 찾는다
    private static List<Transform> FindRootGroups(string[] groupNames)
    {
        var folders = new List<Transform>();
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name != MeshesRootName)
                continue;

            foreach (Transform child in root.transform)
            {
                if (IsGroupName(child.name, groupNames))
                    folders.Add(child);
            }
        }

        return folders;
    }

    // "집12" · "성1"처럼 묶음 이름 + 숫자인지
    private static bool IsGroupName(string name, string[] groupNames)
    {
        string baseName = name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9').Trim();
        foreach (string buildingName in groupNames)
        {
            if (baseName == buildingName)
                return true;
        }

        return false;
    }

    private static int SetLayer(List<Transform> folders, int fromLayer, int toLayer, string undoName)
    {
        Undo.SetCurrentGroupName(undoName);
        int undoGroup = Undo.GetCurrentGroup();
        int count = 0;

        foreach (Transform folder in folders)
        {
            foreach (Transform child in folder.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = child.gameObject;
                if (go.layer != fromLayer || IsExcluded(child, folder))
                    continue;

                Undo.RecordObject(go, undoName);
                go.layer = toLayer;
                count++;
            }
        }

        Undo.CollapseUndoOperations(undoGroup);
        if (count > 0)
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        return count;
    }

    // 주변 소품 폴더 아래, 부서짐·날아감 소품은 건너뛴다
    private static bool IsExcluded(Transform transform, Transform folder)
    {
        if (transform.GetComponentInParent<BreakableProp>(true) != null
            || transform.GetComponentInParent<ScatterProp>(true) != null)
        {
            return true;
        }

        for (Transform current = transform; current != null && current != folder; current = current.parent)
        {
            if (current.name == NearbyPropFolder)
                return true;
        }

        return false;
    }
}
