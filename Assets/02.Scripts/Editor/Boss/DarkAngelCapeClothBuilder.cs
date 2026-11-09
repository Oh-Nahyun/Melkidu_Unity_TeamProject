using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Dark Angel(SKM_k25_Full) 망토·천 조각에 Unity Cloth를 적용한 Prefab Variant를 만든다.
// 원본 FBX·원본 Prefab은 건드리지 않고, Variant에 Cloth 컴포넌트와 천 전용 충돌체만 추가한다.
//
// 메인 망토(SKM_K25_Cloack.002)는 전용 본 없이 spine/clavicle/pelvis/다리 본에 스킨되어 있다.
// 어깨·목 쪽(상체 본 웨이트가 높은 정점)은 고정하고, 아래로 갈수록 스킨 위치에서 벗어날 수 있는 거리를 늘린다.
//
// 천 조각(SKM_K25_Cloth.00x)은 각각 독립된 SkinnedMeshRenderer다. 부착 본에 가장 가까운 끝을 고정하고,
// 부착 본에서 멀어질수록 움직일 수 있는 거리를 늘린다.
public static class DarkAngelCapeClothBuilder
{
    const string BasePrefabPath =
        "Assets/AssetStore/Dark Angel Game Ready Low-poly 3D model/Dark_Angel/Prefabs/SKM_k25_Full.prefab";
    const string VariantPath = "Assets/03.Prefabs/Boss/SKM_k25_Full_CapeCloth.prefab";

    const string CapeObjectName = "SKM_K25_Cloack.002";
    const string ColliderNamePrefix = "CapeCollider";

    // 망토를 몸에 고정시키는 본. 이 본들의 웨이트 합이 클수록 덜 움직인다.
    static readonly HashSet<string> AnchorBones = new HashSet<string>
    {
        "spine_03", "spine_04", "spine_05",
        "neck_01", "neck_02", "head",
        "clavicle_l", "clavicle_r",
        "upperarm_twist_01_l", "upperarm_twist_01_r",
    };

    // 망토 맨 아래 정점이 스킨 위치에서 벗어날 수 있는 최대 거리 (m)
    const float HemMaxDistance = 0.35f;

    // 망토 높이 기준 상단 이 비율까지는 무조건 고정 (목·어깨 라인)
    const float TopPinBand = 0.1f;

    // Cloth 정점과 메시 정점이 이 거리(m) 이상 어긋나면 웨이트·위치를 신뢰할 수 없으므로 중단한다.
    const float MatchTolerance = 0.01f;

    // 충돌 캡슐: 키 → (시작 본, 끝 본, 반지름 m). 여러 Cloth가 같은 캡슐을 공유한다.
    static readonly Dictionary<string, (string start, string end, float radius)> CapsuleDefs =
        new Dictionary<string, (string, string, float)>
        {
            { "Torso", ("spine_01", "neck_01", 0.16f) },
            { "Hips", ("thigh_l", "thigh_r", 0.13f) },
            { "ThighL", ("thigh_l", "calf_l", 0.085f) },
            { "ThighR", ("thigh_r", "calf_r", 0.085f) },
            { "CalfL", ("calf_l", "foot_l", 0.065f) },
            { "CalfR", ("calf_r", "foot_r", 0.065f) },
            { "UpperArmL", ("upperarm_l", "lowerarm_l", 0.055f) },
            { "UpperArmR", ("upperarm_r", "lowerarm_r", 0.055f) },
            { "LowerArmL", ("lowerarm_l", "hand_l", 0.045f) },
            { "LowerArmR", ("lowerarm_r", "hand_r", 0.045f) },
            // 허리 앞 천은 골반·허벅지에 바짝 붙어 있어 기본 캡슐 안쪽에 들어간다. 정지 상태에서 겹치지 않게 얇게 만든 전용 캡슐.
            { "HipsSlim", ("thigh_l", "thigh_r", 0.10f) },
            { "ThighSlimL", ("thigh_l", "calf_l", 0.065f) },
            { "ThighSlimR", ("thigh_r", "calf_r", 0.065f) },
        };

    static readonly string[] CapeColliders = { "Torso", "Hips", "ThighL", "ThighR", "CalfL", "CalfR" };

    // 정지 상태 부유 효과를 줄 부위 (어깨 띠·측면 천·손목 끈). 메인 망토와 허리 앞 천은 기존 물리만 쓴다.
    static readonly string[] FloatingPieceLabels = { "ShoulderStrips", "SideDrapes", "WristRibbon" };

    // 부유 효과를 끌지 판단하는 움직임 감지 본. 공격 시 상체·손이 빠르게 움직인다.
    static readonly string[] FloatingMotionProbes = { "spine_04", "hand_l", "hand_r" };

    // 천 조각별 설정
    class PieceDef
    {
        public string Label;
        public string[] Objects;
        // 이 본에 가장 가까운 끝을 고정한다. null이면 위쪽 끝(허리띠 등)을 고정한다.
        public string AttachBone;
        // 부착 본 기준 거리 범위(또는 높이 범위)에서 고정할 비율 (0~1)
        public float PinFraction;
        // 끝단 정점이 스킨 위치에서 벗어날 수 있는 최대 거리 (m)
        public float MaxDistance;
        public float Stretching;
        public float Bending;
        public float Damping;
        public float WorldVelocityScale;
        public float WorldAccelerationScale;
        // 중력 일부 상쇄용 (조형된 휘날림 형태가 축 처지지 않게)
        public float Lift;
        public float SolverFrequency;
        public string[] Colliders;
    }

    static readonly PieceDef[] Pieces =
    {
        // ① 왼쪽 어깨에서 바깥·뒤로 뻗은 찢어진 천 띠 3개
        new PieceDef
        {
            Label = "ShoulderStrips",
            Objects = new[] { "SKM_K25_Cloth.002", "SKM_K25_Cloth.003", "SKM_K25_Cloth.004" },
            AttachBone = "upperarm_l",
            PinFraction = 0.15f,
            MaxDistance = 0.25f,
            Stretching = 0.95f,
            Bending = 0.15f,
            Damping = 0.2f,
            WorldVelocityScale = 0.6f,
            WorldAccelerationScale = 0.9f,
            Lift = 5f,
            SolverFrequency = 90f,
            Colliders = new[] { "Torso", "UpperArmL", "LowerArmL" },
        },
        // ② 오른쪽 어깨에서 다리 옆까지 길게 늘어진 측면 천 2개
        new PieceDef
        {
            Label = "SideDrapes",
            Objects = new[] { "SKM_K25_Cloth.005", "SKM_K25_Cloth.006" },
            AttachBone = "upperarm_r",
            PinFraction = 0.12f,
            MaxDistance = 0.4f,
            Stretching = 0.95f,
            Bending = 0.2f,
            // 길어서 관성이 크다. 돌진 후 1.5초 넘게 벌어져 있어 감쇠를 높였다.
            Damping = 0.25f,
            WorldVelocityScale = 0.6f,
            WorldAccelerationScale = 0.9f,
            Lift = 0f,
            SolverFrequency = 90f,
            Colliders = new[] { "Torso", "Hips", "ThighR", "CalfR", "UpperArmR", "LowerArmR" },
        },
        // ③ 왼손 손목에서 늘어진 가늘고 긴 끈. 꼬임·떨림을 막기 위해 굽힘 강성과 감쇠를 높인다.
        new PieceDef
        {
            Label = "WristRibbon",
            Objects = new[] { "SKM_K25_Cloth.001" },
            AttachBone = "hand_l",
            PinFraction = 0.1f,
            MaxDistance = 0.2f,
            Stretching = 1f,
            Bending = 0.4f,
            Damping = 0.3f,
            WorldVelocityScale = 0.5f,
            WorldAccelerationScale = 0.7f,
            Lift = 0f,
            SolverFrequency = 120f,
            Colliders = new[] { "LowerArmL", "Hips", "ThighL" },
        },
        // ④ 허리띠에서 발목까지 늘어진 앞쪽 긴 띠 2개
        new PieceDef
        {
            Label = "FrontStrips",
            Objects = new[] { "SKM_K25_Cloth.008", "SKM_K25_Cloth.009" },
            AttachBone = null,
            PinFraction = 0.08f,
            MaxDistance = 0.3f,
            Stretching = 0.95f,
            Bending = 0.2f,
            Damping = 0.25f,
            WorldVelocityScale = 0.6f,
            WorldAccelerationScale = 0.9f,
            Lift = 0f,
            SolverFrequency = 90f,
            Colliders = new[] { "HipsSlim", "ThighL", "ThighR", "CalfL", "CalfR" },
        },
        // ⑤ 허벅지를 덮는 앞판 2개. 다리에 붙어 있어야 하므로 이동 거리를 작게, 굽힘 강성을 높게.
        new PieceDef
        {
            Label = "ThighPanels",
            Objects = new[] { "SKM_K25_Cloth.010", "SKM_K25_Cloth.011" },
            AttachBone = null,
            PinFraction = 0.2f,
            MaxDistance = 0.12f,
            Stretching = 0.95f,
            Bending = 0.4f,
            Damping = 0.3f,
            WorldVelocityScale = 0.5f,
            WorldAccelerationScale = 0.7f,
            Lift = 0f,
            SolverFrequency = 90f,
            Colliders = new[] { "ThighSlimL", "ThighSlimR", "CalfL", "CalfR" },
        },
    };

    [MenuItem("Tools/Dark Angel/Build Cape Cloth Variant")]
    public static void Build()
    {
        GameObject basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefabPath);
        if (basePrefab == null)
        {
            Debug.LogError($"[CapeCloth] 원본 프리팹을 찾을 수 없음: {BasePrefabPath}");
            return;
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
        try
        {
            if (!Setup(instance))
            {
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(VariantPath));
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, VariantPath, out bool success);
            if (!success)
            {
                Debug.LogError("[CapeCloth] Prefab Variant 저장 실패");
                return;
            }

            Debug.Log($"[CapeCloth] Prefab Variant 생성 완료: {VariantPath}", saved);
            EditorGUIUtility.PingObject(saved);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    static bool Setup(GameObject root)
    {
        var bones = new Dictionary<string, Transform>();
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            bones[t.name] = t;
        }

        Dictionary<string, CapsuleCollider> colliders = CreateColliders(bones);

        return SetupCape(root, bones, colliders)
            && SetupPieces(root, bones, colliders)
            && SetupFloating(root, bones);
    }

    // 정지 상태 부유 효과(CapeFloating)를 루트에 붙이고 대상 Cloth·감지 본을 연결한다.
    static bool SetupFloating(GameObject root, Dictionary<string, Transform> bones)
    {
        var cloths = new List<Object>();
        foreach (PieceDef piece in Pieces)
        {
            if (System.Array.IndexOf(FloatingPieceLabels, piece.Label) < 0)
            {
                continue;
            }

            foreach (string objectName in piece.Objects)
            {
                cloths.Add(bones[objectName].GetComponent<Cloth>());
            }
        }

        var probes = new List<Object>();
        foreach (string boneName in FloatingMotionProbes)
        {
            if (!bones.TryGetValue(boneName, out Transform probe))
            {
                Debug.LogError($"[CapeCloth] 부유 감지 본 {boneName} 없음");
                return false;
            }
            probes.Add(probe);
        }

        CapeFloating floating = root.GetComponent<CapeFloating>();
        if (floating == null)
        {
            floating = root.AddComponent<CapeFloating>();
        }

        var serialized = new SerializedObject(floating);
        AssignArray(serialized.FindProperty("_cloths"), cloths);
        AssignArray(serialized.FindProperty("_motionProbes"), probes);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        Debug.Log($"[CapeCloth] CapeFloating: Cloth {cloths.Count}개, 감지 본 {probes.Count}개 연결");
        return true;
    }

    static void AssignArray(SerializedProperty property, List<Object> values)
    {
        property.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    static bool SetupCape(GameObject root, Dictionary<string, Transform> bones, Dictionary<string, CapsuleCollider> colliders)
    {
        if (!TryGetRenderer(bones, CapeObjectName, out SkinnedMeshRenderer smr))
        {
            return false;
        }

        Cloth cloth = GetOrAddCloth(smr);

        // 형태 유지 위주. 늘어남은 거의 막고 굽힘은 부드럽게.
        cloth.stretchingStiffness = 0.9f;
        cloth.bendingStiffness = 0.3f;
        cloth.damping = 0.15f;
        cloth.useGravity = true;
        cloth.friction = 0.5f;
        cloth.useTethers = true;
        // 캐릭터 이동·돌진 시 망토가 따라오는 정도. 1이면 과하게 휘날림.
        cloth.worldVelocityScale = 0.5f;
        cloth.worldAccelerationScale = 0.8f;
        // 성능: 연속 충돌·가상 파티클 끔, 솔버 빈도는 기본(120)보다 낮춤
        cloth.enableContinuousCollision = false;
        cloth.useVirtualParticles = 0f;
        cloth.clothSolverFrequency = 90f;
        cloth.sleepThreshold = 0.1f;
        cloth.capsuleColliders = Pick(colliders, CapeColliders);

        if (!MatchVertices(cloth, smr, out Vector3[] local, out int[] meshIndices))
        {
            return false;
        }

        BoneWeight[] weights = smr.sharedMesh.boneWeights;
        Transform[] smrBones = smr.bones;
        ClothSkinningCoefficient[] coefficients = cloth.coefficients;

        // 캐릭터 위쪽 방향을 망토 로컬 공간으로 변환해 높이를 잰다.
        Vector3 up = smr.transform.InverseTransformDirection(root.transform.up).normalized;
        float top = float.MinValue, bottom = float.MaxValue;
        foreach (Vector3 v in local)
        {
            float h = Vector3.Dot(v, up);
            top = Mathf.Max(top, h);
            bottom = Mathf.Min(bottom, h);
        }
        float span = Mathf.Max(top - bottom, 0.0001f);

        for (int i = 0; i < local.Length; i++)
        {
            float anchor = AnchorWeight(weights[meshIndices[i]], smrBones);

            // 0 = 망토 상단, 1 = 망토 밑단
            float t = Mathf.Clamp01((top - Vector3.Dot(local[i], up)) / span);
            float free = t <= TopPinBand ? 0f : Mathf.InverseLerp(TopPinBand, 1f, t);
            coefficients[i].maxDistance = HemMaxDistance * free * (1f - anchor);
        }

        cloth.coefficients = coefficients;
        LogResult(CapeObjectName, coefficients);
        return true;
    }

    static bool SetupPieces(GameObject root, Dictionary<string, Transform> bones, Dictionary<string, CapsuleCollider> colliders)
    {
        foreach (PieceDef piece in Pieces)
        {
            Transform attach = null;
            if (piece.AttachBone != null && !bones.TryGetValue(piece.AttachBone, out attach))
            {
                Debug.LogError($"[CapeCloth] {piece.Label}: 부착 본 {piece.AttachBone} 없음");
                return false;
            }

            foreach (string objectName in piece.Objects)
            {
                if (!TryGetRenderer(bones, objectName, out SkinnedMeshRenderer smr))
                {
                    return false;
                }

                Cloth cloth = GetOrAddCloth(smr);
                cloth.stretchingStiffness = piece.Stretching;
                cloth.bendingStiffness = piece.Bending;
                cloth.damping = piece.Damping;
                cloth.useGravity = true;
                cloth.externalAcceleration = Vector3.up * piece.Lift;
                cloth.friction = 0.5f;
                cloth.useTethers = true;
                cloth.worldVelocityScale = piece.WorldVelocityScale;
                cloth.worldAccelerationScale = piece.WorldAccelerationScale;
                cloth.enableContinuousCollision = false;
                cloth.useVirtualParticles = 0f;
                cloth.clothSolverFrequency = piece.SolverFrequency;
                cloth.sleepThreshold = 0.1f;
                cloth.capsuleColliders = Pick(colliders, piece.Colliders);

                if (!MatchVertices(cloth, smr, out Vector3[] local, out _))
                {
                    return false;
                }

                // 부착 본에서 가장 가까운 끝(또는 위쪽 끝) = 0, 가장 먼 끝 = 1
                Vector3 attachLocal = attach != null ? smr.transform.InverseTransformPoint(attach.position) : Vector3.zero;
                Vector3 up = smr.transform.InverseTransformDirection(root.transform.up).normalized;
                float near = float.MaxValue, far = float.MinValue;
                float[] distances = new float[local.Length];
                for (int i = 0; i < local.Length; i++)
                {
                    distances[i] = attach != null
                        ? Vector3.Distance(local[i], attachLocal)
                        : -Vector3.Dot(local[i], up);
                    near = Mathf.Min(near, distances[i]);
                    far = Mathf.Max(far, distances[i]);
                }
                float span = Mathf.Max(far - near, 0.0001f);

                ClothSkinningCoefficient[] coefficients = cloth.coefficients;
                for (int i = 0; i < local.Length; i++)
                {
                    float t = (distances[i] - near) / span;
                    float free = t <= piece.PinFraction ? 0f : Mathf.InverseLerp(piece.PinFraction, 1f, t);
                    coefficients[i].maxDistance = piece.MaxDistance * free;
                }

                cloth.coefficients = coefficients;
                LogResult($"{piece.Label}/{objectName}", coefficients);
            }
        }
        return true;
    }

    static Dictionary<string, CapsuleCollider> CreateColliders(Dictionary<string, Transform> bones)
    {
        var result = new Dictionary<string, CapsuleCollider>();
        foreach (KeyValuePair<string, (string start, string end, float radius)> pair in CapsuleDefs)
        {
            (string start, string end, float radius) = pair.Value;
            if (!bones.TryGetValue(start, out Transform a) || !bones.TryGetValue(end, out Transform b))
            {
                Debug.LogWarning($"[CapeCloth] 본 없음: {start} / {end} (캡슐 생략)");
                continue;
            }

            // 시작 본 아래에 붙여 애니메이션을 그대로 따라가게 한다. Y축을 끝 본 방향으로 맞춘다.
            var go = new GameObject($"{ColliderNamePrefix}_{start}_{end}");
            go.transform.SetParent(a, false);
            Vector3 localEnd = a.InverseTransformPoint(b.position);
            float length = localEnd.magnitude;
            go.transform.localPosition = localEnd * 0.5f;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, localEnd.normalized);
            // 레이캐스트 기반 판정(지면 체크 등)에 걸리지 않게 한다
            go.layer = LayerMask.NameToLayer("Ignore Raycast");

            CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = radius;
            capsule.height = length + radius * 2f;
            // 망토 충돌 전용. 다른 콜라이더를 밀어내지 않게 트리거로 둔다.
            capsule.isTrigger = true;

            result[pair.Key] = capsule;
        }
        return result;
    }

    static CapsuleCollider[] Pick(Dictionary<string, CapsuleCollider> colliders, string[] keys)
    {
        var result = new List<CapsuleCollider>();
        foreach (string key in keys)
        {
            if (colliders.TryGetValue(key, out CapsuleCollider capsule))
            {
                result.Add(capsule);
            }
        }
        return result.ToArray();
    }

    static bool TryGetRenderer(Dictionary<string, Transform> bones, string objectName, out SkinnedMeshRenderer smr)
    {
        smr = null;
        if (!bones.TryGetValue(objectName, out Transform t) || !t.TryGetComponent(out smr))
        {
            Debug.LogError($"[CapeCloth] {objectName} SkinnedMeshRenderer를 찾을 수 없음");
            return false;
        }
        return true;
    }

    static Cloth GetOrAddCloth(SkinnedMeshRenderer smr)
    {
        Cloth cloth = smr.GetComponent<Cloth>();
        return cloth != null ? cloth : smr.gameObject.AddComponent<Cloth>();
    }

    // Cloth 정점은 위치가 같은 메시 정점을 하나로 합친 것이다.
    // cloth.vertices가 어떤 좌표 공간으로 나오는지 보장되지 않으므로, 후보 공간마다 메시 정점(바인드/현재 포즈)과의
    // 평균 최근접 거리를 재서 가장 잘 맞는 조합을 고른다. local은 렌더러 로컬 공간 위치.
    static bool MatchVertices(Cloth cloth, SkinnedMeshRenderer smr, out Vector3[] local, out int[] meshIndices)
    {
        local = null;
        meshIndices = null;

        Mesh mesh = smr.sharedMesh;
        Vector3[] meshVerts = mesh.vertices;
        BoneWeight[] weights = mesh.boneWeights;
        Vector3[] clothVerts = cloth.vertices;
        int coefficientCount = cloth.coefficients.Length;

        if (clothVerts.Length == 0 || coefficientCount != clothVerts.Length || weights.Length != meshVerts.Length)
        {
            Debug.LogError(
                $"[CapeCloth] {smr.name}: 정점 정보 불일치 (cloth {clothVerts.Length}, coeff {coefficientCount}, mesh {meshVerts.Length}, weights {weights.Length})");
            return false;
        }

        var baked = new Mesh();
        smr.BakeMesh(baked, true);
        Vector3[] bakedVerts = baked.vertices;
        Object.DestroyImmediate(baked);

        Transform smrT = smr.transform;
        Transform rootBone = smr.rootBone != null ? smr.rootBone : smrT;
        var spaces = new (string name, System.Func<Vector3, Vector3> toLocal)[]
        {
            ("local", v => v),
            ("world", v => smrT.InverseTransformPoint(v)),
            ("rootBone", v => smrT.InverseTransformPoint(rootBone.TransformPoint(v))),
        };
        var targets = new (string name, Vector3[] verts)[] { ("bindPose", meshVerts), ("baked", bakedVerts) };

        int bestSpace = 0, bestTarget = 0;
        float bestError = float.MaxValue;
        for (int s = 0; s < spaces.Length; s++)
        {
            for (int g = 0; g < targets.Length; g++)
            {
                float sum = 0f;
                int count = 0;
                for (int i = 0; i < clothVerts.Length; i += 8)
                {
                    sum += Nearest(spaces[s].toLocal(clothVerts[i]), targets[g].verts, out _);
                    count++;
                }
                float mean = sum / count;
                if (mean < bestError)
                {
                    bestError = mean;
                    bestSpace = s;
                    bestTarget = g;
                }
            }
        }

        local = new Vector3[clothVerts.Length];
        meshIndices = new int[clothVerts.Length];
        float maxError = 0f;
        for (int i = 0; i < clothVerts.Length; i++)
        {
            local[i] = spaces[bestSpace].toLocal(clothVerts[i]);
            maxError = Mathf.Max(maxError, Nearest(local[i], targets[bestTarget].verts, out meshIndices[i]));
        }

        Debug.Log(
            $"[CapeCloth] {smr.name} 정점 매칭: cloth 공간={spaces[bestSpace].name}, 메시={targets[bestTarget].name}, "
            + $"평균 오차={bestError:F5}, 최대 오차={maxError:F5}");

        if (maxError > MatchTolerance)
        {
            Debug.LogError($"[CapeCloth] {smr.name}: Cloth 정점과 메시 정점이 맞지 않아 고정 영역을 계산할 수 없음. Cloth 인스펙터에서 직접 칠해야 함");
            return false;
        }
        return true;
    }

    static void LogResult(string label, ClothSkinningCoefficient[] coefficients)
    {
        int pinned = 0;
        foreach (ClothSkinningCoefficient c in coefficients)
        {
            if (c.maxDistance <= 0f)
            {
                pinned++;
            }
        }
        Debug.Log($"[CapeCloth] {label}: Cloth 정점 {coefficients.Length}개 중 고정 {pinned}개");
    }

    static float AnchorWeight(BoneWeight w, Transform[] bones)
    {
        return Weight(w.boneIndex0, w.weight0, bones)
            + Weight(w.boneIndex1, w.weight1, bones)
            + Weight(w.boneIndex2, w.weight2, bones)
            + Weight(w.boneIndex3, w.weight3, bones);
    }

    static float Weight(int index, float weight, Transform[] bones)
    {
        if (weight <= 0f || index < 0 || index >= bones.Length || bones[index] == null)
        {
            return 0f;
        }
        return AnchorBones.Contains(bones[index].name) ? weight : 0f;
    }

    // 가장 가까운 정점까지의 거리. 정점 수가 천 개 남짓이라 전수 검색으로 충분하다.
    static float Nearest(Vector3 p, Vector3[] verts, out int index)
    {
        index = 0;
        float best = float.MaxValue;
        for (int i = 0; i < verts.Length; i++)
        {
            float d = (verts[i] - p).sqrMagnitude;
            if (d < best)
            {
                best = d;
                index = i;
            }
        }
        return Mathf.Sqrt(best);
    }
}
