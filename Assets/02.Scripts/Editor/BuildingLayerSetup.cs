using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tools → Map → 건물 레이어 정리.
// 씬 오브젝트 정리(SceneOrganizer)로 묶어 둔 건물만 Default에서 Environment 레이어로 옮긴다.
// 플레이어 카메라(CinemachineThirdPersonFollow)는 Ground · Environment에만 부딪혀 앞으로 당겨지므로,
// 건물이 Default로 남아 있으면 건물을 등졌을 때 카메라가 벽을 뚫고 건물 안이 보인다.
// 대상:
// - 구역 안: 구역(StageZone) 바로 아래 "건물" 폴더
// - 구역 밖: Meshes 바로 아래 건물 묶음 (집 · 성 · 오두막 · 돌담 · 풍차 · 물레방아 · 망루 · 우물 + 번호)
// 데크(다리 · 나무 발판)는 건물로 보지 않는다. 난간 기둥이 좁게 늘어서 있어 Environment면 다리를 건널 때 카메라가 기둥에 걸려
// 플레이어 몸까지 당겨진다(1인칭처럼 보임). 속이 비어 건물 안이 보일 일도 없으므로 Default로 두어 카메라가 지나가게 한다.
// 이미 Environment로 옮긴 데크는 "데크를 Default로 (카메라 통과)"로 되돌린다.
// 건물 묶음 안의 "주변 소품" 폴더, 부서짐·날아감 소품, Default가 아닌 오브젝트는 건드리지 않는다.
// 플레이어·적과의 충돌, NavMesh 굽기는 Default일 때와 같다 (Environment도 둘 다와 부딪히고 굽기에 들어간다).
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
