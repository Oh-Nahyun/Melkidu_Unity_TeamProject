using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 보스 페이즈 전환 연출 (스토리보드 5컷). 보스 프리팹에 붙이고, BossController 가 1페이즈 체력이 다 닳으면 부른다.
// 1컷 : 가짜 사망. 보스가 쓰러져 있고 플레이어는 평소처럼 움직인다 (플레이어 카메라 그대로, 체력바가 타며 사라진다). 이 컷은 BossController 가 기다린다
// 암전 → 2컷 : 쓰러진 보스를 손 너머 위에서 내려다본다. 축 늘어져 있던 오른손이 갑자기 손가락을 쫙 펼쳐 땅을 짚고, 손가락을 할퀴듯 세운 채
//              팔꿈치를 굽히며 손을 몸 쪽으로 끌어당기다가 (손가락은 처음 펼친 자세 그대로, 주먹은 쥐지 않는다), 몸을 일으키려는 순간 끊는다 (공포 영화처럼)
// 암전 → 2-1컷 : 한 발을 디딘 자세부터 일어나는 다리를 옆에서 가까이 잡는다
// 암전 → 2-2컷 : 일어난 보스가 바라보는 플레이어의 검을 클로즈업한다
// 암전 → 3컷 : 선 채로 플레이어를 보며 고개를 살짝 갸웃한다. 고개가 돌아올 때 붉은 빛이 번쩍이며 얼굴 VFX 가 함께 켜진다
// 암전 → 4컷 : 보스 시점으로 가슴 앞에 든 두 손을 내려다본다. 원본 검의 기운이 왼손바닥으로 빨려 들어 모였다 터지며 검이 타오르듯 생겨나고, 주먹 모양대로 정수로 쥔다
//              (5컷에서 손을 내리며 원래 역수 자세로 돌아간다)
// 암전 → 5컷 : 전투 준비 자세를 낮은 정면에서 전신으로 잡았다가, 카메라가 물러나며 플레이어 숄더뷰로 돌아간다
// 암전부터는 연출 매니저(CinematicManager)에 재생을 맡긴다(Request). 첫 암전 동안 보스와 플레이어를 1페이즈 전투를 시작한 자리 (등장 연출이 끝난 자리,
// BossController 가 기록)로 옮기고, 2-1컷부터는 보스를 그 자리에 세워 2페이즈 전투도 그 자리에서 시작한다.
// 전투를 시작한 자리는 등장 연출이 착지한 자리다 (BossIntroCinematic._fixedLandingPosition). 따로 정하려면 _bossStagePosition 을 켠다.
// 암전부터는 연출 전용 카메라(BossCinematicCamera)로 찍고, 플레이어 조작을 막고 HUD 를 숨긴 채 위아래 레터박스를 띄운다.
// 암전부터는 ESC 두 번으로 건너뛸 수 있다. 건너뛰면 왼손 검 · 얼굴 VFX 를 켜고 대기 자세로 세워 2페이즈 모습으로 맞춘다
[DefaultExecutionOrder(ExecutionOrder)]
public class BossPhaseCinematic : MonoBehaviour
{
    // 플레이어 스크립트(0)와 Cinemachine(카메라 이동)이 돈 뒤에 연출 카메라·플레이어 방향을 정한다
    private const int ExecutionOrder = 200;

    [Header("1컷 : 쓰러져 있는 시간 (초). 플레이어는 이긴 줄 알고 움직인다")]
    [SerializeField, Min(0f)] private float _fakeDeathDuration = 8f;

    [Header("연출 자리 고정 : 첫 암전 동안 보스(쓰러진 몸 · 떨어뜨린 검)와 플레이어를 1페이즈 전투를 시작한 순간의 자리 · 방향으로 옮긴다")]
    [SerializeField] private bool _startAtBattleStart = true;

    [Tooltip("켜면 보스는 전투를 시작한 자리 (등장 연출 착지 자리, BossIntroCinematic._fixedLandingPosition) 대신 " +
        "_bossStagePosition (월드 좌표, 높이는 땅에 맞춘다)에 둔다. 2페이즈 전투도 이 자리에서 시작한다. 보통은 꺼 두고 착지 자리를 쓴다")]
    [SerializeField] private bool _useBossStagePosition;

    [SerializeField] private Vector3 _bossStagePosition = new Vector3(-101.961f, 75.89f, -996.423f);

    [Header("암전 : 모든 컷 사이마다 어두워짐 → 머묾 → 밝아짐 (초, 합 2.5초)")]
    [SerializeField, Min(0.01f)] private float _blackoutFadeOut = 0.75f;

    [SerializeField, Min(0f)] private float _blackoutHold = 1.25f;
    [SerializeField, Min(0.01f)] private float _blackoutFadeIn = 0.5f;

    [Header("2컷 : 축 늘어진 오른손이 손가락을 펼쳐 땅을 짚고, 손등을 둥글게 세웠다가 손끝으로 땅을 긁으며 끌어당긴다 (손 클로즈업)")]
    [SerializeField, Min(0.1f)] private float _scrapeShotDuration = 5f;

    [Tooltip("늘어져 있던 손이 들렸다가 손가락을 쫙 펼쳐 땅을 내리짚는 시점과, 들렸다 내리짚는 데 걸리는 시간 (초). 손가락 클립(Boss_PhaseHandScrape)과 맞춘다")]
    [SerializeField, Min(0f)] private float _slamTime = 0.6f;

    [SerializeField, Min(0.01f)] private float _slamDuration = 0.15f;

    [Tooltip("내리짚기 전에 손이 들리는 높이 (m)")]
    [SerializeField, Min(0f)] private float _slamLift = 0.05f;

    [Tooltip("손끝은 땅에 둔 채 손바닥·손등을 둥글게 들어 올리기 시작하는 시점과 시간 (초), 들리는 높이 (m), 손끝이 아래로 향하는 각도 (도)")]
    [SerializeField, Min(0f)] private float _archStartTime = 1.7f;

    [SerializeField, Min(0.01f)] private float _archDuration = 1f;
    [SerializeField, Min(0f)] private float _archLift = 0f;
    [SerializeField, Range(0f, 60f)] private float _archPitch = 0f;

    [Tooltip("손끝으로 땅을 긁으며 몸 쪽으로 끌어당기기 시작하는 시점, 긁는 시간 (초), 끌어당기는 동안 끊기듯 힘이 들어가는 횟수")]
    [SerializeField, Min(0f)] private float _scrapeStartTime = 2.9f;

    [SerializeField, Min(0.01f)] private float _scrapeDuration = 1.4f;
    [SerializeField, Min(1)] private int _scrapeJerks = 3;

    [Tooltip("짚는 자리를 쓰러진 손에서 어깨 쪽으로 당기는 거리와, 할퀴듯 세운 손을 팔꿈치를 굽히며 몸(어깨) 쪽으로 끌어당기는 거리 (m)")]
    [SerializeField, Min(0f)] private float _plantPullIn = 0.05f;

    [SerializeField, Min(0f)] private float _scrapeDistance = 0.22f;

    [Tooltip("끌어당기며 팔꿈치가 들려 굽는 높이 (m)")]
    [SerializeField, Min(0f)] private float _elbowBendLift = 0.22f;

    [Tooltip("손바닥을 편 손목 높이 (m)와, 다 끌어당겼을 때 손끝이 아래로 향하는 각도 (도)")]
    [SerializeField, Min(0f)] private float _palmHeight = 0.03f;

    [SerializeField, Range(0f, 60f)] private float _scrapeWristPitch = 0f;

    [Tooltip("끌어당긴 손에 힘을 실어 몸을 일으키기 시작하는 시점과 일으키는 시간 (초). 윗몸이 살짝 들리는 순간 2-1컷(일어나기)으로 넘어간다")]
    [SerializeField, Min(0f)] private float _riseStartTime = 4.2f;

    [SerializeField, Min(0.01f)] private float _riseDuration = 0.8f;

    [Tooltip("몸을 일으키며 몸통이 들리는 높이 (m)와, 머리 쪽이 들리도록 몸을 세우는 각도 (도)")]
    [SerializeField, Min(0f)] private float _riseLift = 0.05f;

    [SerializeField, Range(0f, 45f)] private float _riseAngle = 10f;

    [Tooltip("몸을 일으키며 고개를 카메라 쪽으로 드는 정도 (0 = 들지 않음)")]
    [SerializeField, Range(0f, 1f)] private float _riseHeadLookWeight = 0.4f;

    [Tooltip("카메라 구도 : 손 앞쪽 위에서 손을 크게 담고, 그 너머로 몸이 보인다. " +
        "시선을 손에서 몸 쪽으로 옮긴 정도 (0 = 손, 1 = 몸 가운데), 시선에서 떨어진 거리·높이 (m)")]
    [SerializeField, Range(0f, 1f)] private float _scrapeFocusBlend = 0.08f;

    [SerializeField, Min(0.1f)] private float _scrapeCameraDistance = 0.55f;
    [SerializeField] private float _scrapeCameraHeight = 0.5f;

    [Tooltip("시선을 머리 쪽(화면 오른쪽)으로 옮기는 거리 (m)")]
    [SerializeField] private float _scrapeScreenShift = 0f;

    [Tooltip("컷 동안 다가가는 거리 (m)와 화각")]
    [SerializeField, Min(0f)] private float _scrapeCameraPush = 0.08f;

    [SerializeField, Range(10f, 90f)] private float _scrapeFov = 45f;

    [Tooltip("내리짚는 순간 화면이 덜컥 흔들리는 세기 (m)와 시간 (초)")]
    [SerializeField, Min(0f)] private float _slamShakeAmplitude = 0.02f;

    [SerializeField, Min(0.01f)] private float _slamShakeDuration = 0.25f;

    [Tooltip("손에서 떨어뜨린 검을 손잡이 쪽에서 칼끝 방향으로 밀어 두는 거리 (m). 펼친 손가락과 겹치지 않게 한다")]
    [SerializeField, Min(0f)] private float _droppedSwordPush = 0.4f;

    [Tooltip("1컷 (가짜 사망)에서 사망 동작(Death)이 이만큼 진행되면 쥔 검을 놓는다 (0~1).\n" +
             "무릎 꿇은 자세에서 앞으로 엎어지기 시작할 때 (0.75 쯤) 놓아야 쓰러지며 검을 떨구는 것처럼 보인다")]
    [SerializeField, Range(0f, 1f)] private float _swordReleaseProgress = 0.75f;

    [Tooltip("쓰러지기 시작하고 이 시간이 지나도 사망 동작이 그만큼 진행되지 않으면 그냥 놓는다 (초)")]
    [SerializeField, Min(0f)] private float _swordReleaseTimeout = 5f;

    [Tooltip("놓은 검이 손에서 땅에 눕기까지 걸리는 시간 (초). 그동안 엎어지는 손을 따라가, 몸이 땅에 닿을 때쯤 손 앞쪽 땅에 눕는다")]
    [SerializeField, Min(0.01f)] private float _swordFallDuration = 0.45f;

    [Tooltip("놓은 검이 앞으로 던져지듯 떨어지며 그리는 포물선 높이 (m)")]
    [SerializeField, Min(0f)] private float _swordDropHopHeight = 0.08f;

    [Tooltip("검이 땅에 닿을 때 이는 흙먼지 크기 (땅 짚기 흙먼지 프리팹 기준 배율)")]
    [SerializeField, Min(0f)] private float _swordLandDustScale = 0.4f;

    [Tooltip("땅을 짚을 때 이는 흙먼지와, 긁는 손끝을 따라가는 흙먼지 (끝나면 스스로 사라지는 프리팹)")]
    [SerializeField] private GameObject _plantDustPrefab;

    [SerializeField] private GameObject _scrapeDustPrefab;
    [SerializeField, Min(0.01f)] private float _handDustScale = 0.3f;

    [Header("2-1컷 : 보스가 일어난다 (다리 클로즈업)")]
    [Tooltip("일어나기 동작(PhaseStandingUp, Standing Up) : 시작·끝 진행도 (0~1, 한 발을 디딘 데서 시작해 다 일어선 데서 끊는다)와 재생 속도, " +
        "다 일어선 뒤 일어나기 동작을 이어 재생하며 머무는 시간 (초, Idle 로 넘어가지 않는다)")]
    [SerializeField, Range(0f, 1f)] private float _standUpStartProgress = 0.5f;

    [SerializeField, Range(0f, 1f)] private float _standUpEndProgress = 0.76f;
    [SerializeField, Range(0.1f, 3f)] private float _getUpSpeed = 1.3f;

    [SerializeField, Min(0f)] private float _getUpHold = 0.4f;

    [Tooltip("두 무릎 가운데를 옆에서 보는 카메라 : 보스에서 떨어진 거리·높이 (m), 화각, 컷 동안 다가가는 거리 (m)")]
    [SerializeField, Min(0.5f)] private float _getUpCameraDistance = 1.3f;

    [SerializeField] private float _getUpCameraHeight = 0.35f;
    [SerializeField, Range(10f, 90f)] private float _getUpFov = 40f;
    [SerializeField, Min(0f)] private float _getUpCameraPush = 0.15f;

    [Header("2-2컷 : 일어난 보스가 바라보는 플레이어의 검 클로즈업")]
    [SerializeField, Min(0.1f)] private float _playerSwordShotDuration = 2.4f;

    [Tooltip("검날 납작한 면에서 카메라까지 거리 (m), 화각, 시선이 손잡이 → 칼끝으로 훑는 구간 (검 길이 비율, -0.5 = 손잡이 끝, 0.5 = 칼끝)")]
    [SerializeField, Min(0.05f)] private float _playerSwordCameraDistance = 0.65f;

    [SerializeField, Range(10f, 90f)] private float _playerSwordFov = 28f;
    [SerializeField] private Vector2 _playerSwordSweep = new Vector2(-0.3f, 0.4f);

    [Tooltip("검날을 따라 미끄러지는 반짝임 빛 : 색·세기·거리 (m)")]
    [SerializeField] private Color _playerSwordGlintColor = new Color(0.75f, 0.85f, 1f, 1f);

    [SerializeField, Min(0f)] private float _playerSwordGlintIntensity = 0.5f;
    [SerializeField, Min(0.01f)] private float _playerSwordGlintRange = 0.2f;

    [Header("3컷 : 선 채로 고개를 살짝 갸웃 → 붉은 빛과 함께 얼굴 VFX 가 켜지는 얼굴 클로즈업")]
    [SerializeField, Min(0.1f)] private float _faceShotDuration = 5f;

    [Tooltip("얼굴 앞 카메라 거리 : 시작 → 끝 (m). 머리·어깨가 들어오는 거리에서 시작해 얼굴로 천천히 다가간다")]
    [SerializeField, Min(0.2f)] private float _faceStartDistance = 1.35f;

    [SerializeField, Min(0.2f)] private float _faceEndDistance = 0.95f;
    [SerializeField] private float _faceHeightOffset = -0.08f;
    [SerializeField, Range(10f, 90f)] private float _faceStartFov = 30f;
    [SerializeField, Range(10f, 90f)] private float _faceEndFov = 25f;
    [SerializeField, Min(0.01f)] private float _faceLookSmoothTime = 0.25f;

    [Tooltip("3·4컷 동안 오른손 검이 얼굴을 가리지 않게 내려 드는 손 자리 (가슴 기준, x = 보스 오른쪽, y = 위, z = 보스 앞), " +
        "팔꿈치가 향할 자리, 칼끝 방향 (보스 기준)")]
    [SerializeField] private Vector3 _swordHandRestOffset = new Vector3(0.38f, -0.6f, 0.05f);

    [SerializeField] private Vector3 _swordElbowHintOffset = new Vector3(0.5f, -0.25f, -0.15f);
    [SerializeField] private Vector3 _swordRestDirection = new Vector3(0.3f, -0.85f, -0.25f);

    [Tooltip("갸웃하기 시작한 뒤 고개가 돌아오며 얼굴 VFX 가 켜지기 시작하는 시점 (초)")]
    [SerializeField, Min(0f)] private float _faceEffectTime = 2.9f;

    [Tooltip("켜지기 전 예고 깜빡임 : 켜짐·꺼짐 시간을 번갈아 (초). 비워두면 붉은 빛이 번쩍이는 순간 바로 켜진다")]
    [SerializeField] private float[] _faceFlickerTimes = { };

    [Tooltip("켜질 때 크기 : 켜지는 순간 → 최대로 부풀었다 → 1 로 가라앉는다. 부푸는 시간과 전체 시간 (초)")]
    [SerializeField, Min(0.01f)] private float _faceIgniteStartScale = 1f;

    [SerializeField, Min(1f)] private float _faceSwellScale = 1.35f;
    [SerializeField, Min(0.01f)] private float _faceSwellRiseDuration = 0.3f;
    [SerializeField, Min(0.01f)] private float _faceSwellDuration = 1.1f;

    [Tooltip("얼굴을 비추는 붉은 빛 : 최대 세기와 거리 (m). 얼굴 VFX 가 켜지는 순간 번쩍이고, 조금 가라앉아 연출이 끝날 때까지 켜져 있다")]
    [SerializeField, Min(0f)] private float _faceGlowIntensity = 1.2f;

    [SerializeField, Min(0.01f)] private float _faceGlowRange = 0.3f;

    [Tooltip("번쩍인 뒤 연출이 끝날 때까지 켜 두는 빛 세기 (최대 세기 기준 비율). 얼굴 VFX 가 켜져 있는 것이 잘 보이게 한다")]
    [SerializeField, Range(0f, 1f)] private float _faceGlowSustainRatio = 0.7f;
    [SerializeField] private Color _faceGlowColor = new Color(1f, 0.08f, 0.06f, 1f);

    [Tooltip("크게 켜질 때 화면이 좁아지는 각도 (도)와 흔들림 세기 (m)")]
    [SerializeField, Min(0f)] private float _faceIgniteFovKick = 4f;

    [SerializeField, Min(0f)] private float _faceIgniteShakeAmplitude = 0.02f;

    [Tooltip("켜질 때 소리 (비워두면 없음)")]
    [SerializeField] private SoundCue _faceIgniteCue;

    [Header("4컷 : 보스 시점 탑뷰로 두 손을 내려다보며 검 복제")]
    [SerializeField, Min(0.1f)] private float _handLookShotDuration = 4.5f;

    [Tooltip("머리 기준 카메라 자리 (x = 보스 오른쪽, y = 위, z = 보스 앞). 두건·머리 장식에 가리지 않게 얼굴 앞 위에서 두 손을 내려다본다")]
    [SerializeField] private Vector3 _povCameraOffset = new Vector3(0f, 0.1f, 0.25f);

    [Tooltip("두 손 가운데에서 화면 가운데로 둘 자리를 옮기는 거리 (보스 기준, m). 위로 옮길수록 손이 화면 아래로 간다")]
    [SerializeField] private Vector3 _povLookOffset = new Vector3(0f, 0.06f, 0.04f);

    [SerializeField, Min(0f)] private float _povPush = 0.08f;
    [SerializeField, Range(10f, 90f)] private float _povFov = 44f;

    [Tooltip("왼손을 드는 자리 (가슴 기준, x = 보스 오른쪽, y = 위, z = 보스 앞)와 팔꿈치가 향할 자리. IK 로 애니메이션 위에 덧입힌다")]
    [SerializeField] private Vector3 _handHoldOffset = new Vector3(-0.15f, 0.1f, 0.35f);

    [SerializeField] private Vector3 _elbowHintOffset = new Vector3(-0.5f, -0.3f, 0.05f);

    [Tooltip("오른손(원본 검)을 왼손 옆에 나란히 드는 자리 (가슴 기준), 팔꿈치가 향할 자리, 칼끝 방향 (보스 기준)")]
    [SerializeField] private Vector3 _swordHandShowOffset = new Vector3(0.15f, 0.1f, 0.35f);

    [SerializeField] private Vector3 _swordShowElbowHintOffset = new Vector3(0.5f, -0.3f, 0.05f);
    [SerializeField] private Vector3 _swordShowDirection = new Vector3(-0.05f, 0.25f, 1f);

    [Tooltip("검이 생겨난 뒤 연출이 끝날 때까지, 왼손 검날이 뚫지 않게 피할 몸통 반지름 (m, 엉덩이 ~ 머리 축 기준)과 손잡이에서 칼끝까지 길이 (m)")]
    [SerializeField, Min(0.05f)] private float _leftSwordBodyRadius = 0.25f;

    [SerializeField, Min(0.1f)] private float _leftSwordBladeLength = 1.2f;

    [Tooltip("5컷에서 들었던 두 손을 내리는 시간 (초)")]
    [SerializeField, Min(0.01f)] private float _handLowerDuration = 0.6f;


    [Tooltip("손을 살피기 시작한 뒤 손바닥에 힘이 모이기 시작하는 시점과 모이는 시간 (초). 손가락 클립이 이 끝에 맞춰 검을 쥔다")]
    [SerializeField, Min(0f)] private float _chargeStartTime = 1f;

    [SerializeField, Min(0.05f)] private float _chargeDuration = 1.3f;

    [Tooltip("힘이 모이는 동안 손바닥에서 점점 밝아지는 붉은 빛의 최대 세기와 거리 (m)")]
    [SerializeField, Min(0f)] private float _chargeGlowIntensity = 3f;

    [SerializeField, Min(0.01f)] private float _chargeGlowRange = 0.5f;

    [Tooltip("힘이 모이는 동안 검이 가장자리부터 타오르듯 (디졸브) 생겨나는 시간 (초). 힘이 터지는 순간 다 생겨나도록 그만큼 앞서 시작한다")]
    [SerializeField, Min(0.05f)] private float _swordAppearDuration = 1.2f;


    [Tooltip("검이 타오르듯 생겨날 때 쓰는 디졸브 머티리얼 (Elite/DissolveLit). 검 던지기 패턴의 디졸브보다 가장자리가 넓고 밝은 M_BossSwordForgeDissolve")]
    [SerializeField] private Material _swordDissolveMaterial;

    [Tooltip("플레이어 무기 전환 VFX 를 흉내 낸 응축(손바닥) · 해방(터짐) · 검 기운 (SkillCopy 폴더)")]
    [SerializeField] private GameObject _chargeEffectPrefab;

    [SerializeField] private GameObject _releaseEffectPrefab;
    [SerializeField] private GameObject _bladeAuraPrefab;

    [Tooltip("검이 생겨나는 순간 검날 전체에서 터지는 불티·섬광·검은 연기 (VFX_BossCopy_SwordForge)와, 손바닥에서 함께 터지는 폭발 (VFX_BossSlamExplosion)·그 크기")]
    [SerializeField] private GameObject _forgeEffectPrefab;

    [SerializeField] private GameObject _releaseBurstPrefab;
    [SerializeField, Min(0.01f)] private float _releaseBurstScale = 0.15f;

    [Tooltip("힘이 모이는 동안 원본 검에서 왼손바닥으로 휘어 날아드는 붉은 기운 줄기 : 빛 꼬리 머티리얼 (Boss/GlowTrail), 나오는 간격·날아가는 시간·꼬리 시간 (초), 굵기 (m)")]
    [SerializeField] private Material _transferTrailMaterial;

    [SerializeField, Min(0.02f)] private float _transferInterval = 0.08f;
    [SerializeField, Min(0.05f)] private float _transferDuration = 0.3f;
    [SerializeField, Min(0.01f)] private float _transferTrailTime = 0.18f;
    [SerializeField, Min(0.001f)] private float _transferWidth = 0.035f;
    [SerializeField] private Color _transferColor = new Color(1f, 0.12f, 0.08f, 1f);

    [Tooltip("새 검에 검 기운이 피어오르는 시간 (초). 지나면 서서히 사라진다")]
    [SerializeField, Min(0f)] private float _bladeAuraDuration = 2.2f;

    [Tooltip("힘이 터질 때 화면이 순간 좁아지는 각도 (도)와 돌아오는 시간 (초)")]
    [SerializeField, Min(0f)] private float _releaseFovKick = 5f;

    [SerializeField, Min(0.01f)] private float _releaseFovKickDuration = 0.35f;

    [Tooltip("힘이 터지는 순간 느려지는 시간 배율, 느린 채 머무는 시간과 원래 빠르기로 돌아오는 시간 (실제 초). 불티·섬광이 천천히 흩어지는 것을 보여 준다")]
    [SerializeField, Range(0.05f, 1f)] private float _releaseSlowScale = 0.2f;

    [SerializeField, Min(0f)] private float _releaseSlowHold = 0.45f;
    [SerializeField, Min(0.01f)] private float _releaseSlowRecover = 0.3f;

    [Tooltip("힘이 터지며 검이 다 생겨나는 순간 검날 가운데에서 함께 터지는 섬광 크기 (해방 VFX 기준 배율)")]
    [SerializeField, Min(0f)] private float _forgeCompleteFlashScale = 0.4f;

    [Header("5컷 : 전투 준비 자세를 정면에서 잡았다가, 카메라가 물러나며 플레이어 숄더뷰로 돌아가기")]
    [Tooltip("보스 정면 카메라 거리·높이 (m), 화각, 머무는 시간 (초), 머무는 동안 다가가는 거리 (m)")]
    [SerializeField, Min(0.5f)] private float _returnFrontDistance = 3f;

    [SerializeField] private float _returnFrontHeight = 0.8f;
    [SerializeField, Range(10f, 90f)] private float _returnFrontFov = 40f;
    [SerializeField, Min(0f)] private float _returnFrontHold = 1.2f;
    [SerializeField, Min(0f)] private float _returnFrontPush = 0.3f;

    [Tooltip("정면 카메라가 바라보는 높이 (m)와 화면 세로에 다 담을 높이 (m, 발끝 ~ 머리 위 여유). " +
        "플레이어가 가까워 카메라를 당겨야 하면 화각을 넓혀 전투 준비 자세 전체가 보이게 한다")]
    [SerializeField, Min(0f)] private float _returnFrontLookHeight = 1f;

    [SerializeField, Min(0.1f)] private float _returnFrontFrameHeight = 2.4f;

    [Tooltip("정면에서 플레이어 숄더뷰로 돌아가는 시간 (초)")]
    [SerializeField, Min(0.1f)] private float _returnShotDuration = 2.4f;

    [Tooltip("돌아가는 길이 위·뒤로 부푸는 정도 (m)")]
    [SerializeField, Min(0f)] private float _returnPullBack = 2.5f;

    [Tooltip("돌아가는 길 몇 % 지점부터 레터박스를 걷을지, 몇 % 지점에서 잠깐 걸었던 보스 고정을 풀지")]
    [SerializeField, Range(0f, 1f)] private float _letterboxOutStart = 0.55f;

    [SerializeField, Range(0f, 1f)] private float _lockOnReleaseProgress = 0.85f;

    [Header("화면 · 카메라 흔들림")]
    [SerializeField, Range(0f, 0.3f)] private float _letterboxHeight = 0.11f;

    [SerializeField, Min(0f)] private float _handheldAmplitude = 0.02f;
    [SerializeField, Min(0f)] private float _handheldFrequency = 0.5f;

    [Tooltip("힘이 모일 때 점점 커지는 떨림 최대 세기, 터질 때 흔들림 세기 (m)와 터질 때 흔들림 시간 (초)")]
    [SerializeField, Min(0f)] private float _chargeShakeAmplitude = 0.015f;

    [SerializeField, Min(0f)] private float _releaseShakeAmplitude = 0.05f;
    [SerializeField, Min(0.01f)] private float _releaseShakeDuration = 0.4f;

    // 컷 안에서 컷이 시작된 뒤 Delay 초에 내는 연출 효과음 하나
    [System.Serializable]
    private struct ShotSound
    {
        public SoundCue Cue;
        public float Delay;

        public ShotSound(SoundCue cue, float delay)
        {
            Cue = cue;
            Delay = delay;
        }
    }

    [Header("연출 효과음 : 컷마다 컷이 시작된 뒤 몇 초에 낼지 (2D 소리, 비워두면 없음). 3컷 얼굴 임팩트는 _faceIgniteCue 로 얼굴 VFX 가 켜질 때 낸다")]
    [SerializeField] private ShotSound[] _scrapeShotSounds;

    [SerializeField] private ShotSound[] _getUpShotSounds;
    [SerializeField] private ShotSound[] _playerSwordShotSounds;
    [SerializeField] private ShotSound[] _faceShotSounds;
    [SerializeField] private ShotSound[] _handLookShotSounds;
    [SerializeField] private ShotSound[] _returnShotSounds;

    [Header("연출 효과음 : 4컷 검 복제가 터지며 검이 완성되는 순간 (비워두면 없음)")]
    [SerializeField] private SoundCue _swordForgedCue;

    [Header("건너뛸 때 남은 연출 효과음을 줄여 끄는 시간 (초)")]
    [SerializeField, Min(0f)] private float _skipSoundFadeTime = 0.3f;

    // 지금 연출에서 낸 효과음. 건너뛰면 줄여 끈다
    private readonly List<SoundHandle> _cinematicSounds = new List<SoundHandle>();

    // Input System 프로젝트 액션 중 플레이어 조작 맵 이름. 연출 동안 통째로 끈다
    private const string PlayerActionMapName = "Player";

    // 오른손가락만 덮어쓰는 애니메이터 레이어 (BossRightFingersMask). 평소에는 가중치 0
    private const string FingerLayerName = "PhaseFingers";

    /// <summary>
    /// 몸·얼굴을 겨누는 높이 (m)
    /// </summary>
    private const float BodyLookHeight = 1.2f;

    private const float FallbackHeadHeight = 1.4f;

    /// <summary>
    /// 땅을 찾는 레이를 쏘는 높이와 길이 (m)
    /// </summary>
    private const float GroundProbeHeight = 1f;

    private const float GroundProbeDistance = 3f;

    /// <summary>
    /// 정해 둔 보스 자리(_bossStagePosition)의 땅을 찾는 레이 : 그 자리 위 높이와 길이 (m), 땅으로 볼 레이어.
    /// 적어 둔 높이가 실제 땅과 1m 넘게 달라도 찾도록 넉넉히 쏜다
    /// </summary>
    private const float StageGroundProbeHeight = 2f;

    private const float StageGroundProbeDistance = 6f;
    private const int StageGroundMask = (1 << Layers.Ground) | (1 << Layers.Environment);

    /// <summary>
    /// 땅에 눕힌 검이 땅에 닿는 자리 : x = 검 축 위치 (검 기준 앞, m), y = 그 자리 검 축에서 땅까지 (두께 절반, m).
    /// 손잡이 끝 공 · 코등이 · 검날 · 칼끝 순서 (메시 크기에서 잰 값)
    /// </summary>
    private static readonly Vector2[] DroppedSwordSupports =
    {
        new Vector2(-0.2f, 0.032f),
        new Vector2(0.2f, 0.02f),
        new Vector2(0.6f, 0.013f),
        new Vector2(1f, 0.013f),
        new Vector2(1.2f, 0.003f),
    };


    /// <summary>
    /// 땅을 긁는 동안 팔꿈치를 굽힐 자리 : 땅 위 높이와 쓰러진 팔꿈치에서 몸 쪽으로 옮기는 거리 (m)
    /// </summary>
    private const float ElbowHintHeight = 0.08f;

    private const float ElbowHintInward = 0.06f;

    /// <summary>
    /// 땅을 긁는 손의 떨림 크기 (m)와 빠르기
    /// </summary>
    private const float ScrapeTremble = 0.005f;

    private const float ScrapeTrembleFrequency = 14f;

    /// <summary>
    /// 땅에 박히지 않게 볼 오른손가락 마디 (손가락마다 첫 마디 → 끝마디)
    /// </summary>
    private static readonly HumanBodyBones[][] RightFingerBones =
    {
        new[] { HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal },
        new[] { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal },
        new[] { HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal },
        new[] { HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal },
        new[] { HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal },
    };

    /// <summary>
    /// 끝마디에서 손가락 끝까지 어림 길이, 손이 땅 위에 남겨 둘 여유 (m), 박힌 깊이를 한 프레임에 따라잡는 비율
    /// </summary>
    private const float FingertipLength = 0.025f;

    private const float GroundClearance = 0.008f;
    private const float GroundLiftFollow = 0.6f;

    /// <summary>
    /// 윗몸을 들어 올리는 동안 끊기듯 힘이 들어가는 횟수
    /// </summary>
    private const int RiseJerks = 2;

    /// <summary>
    /// 일어나기 동작이 끝나지 않을 때 기다리는 최대 시간 (초)
    /// </summary>
    private const float GetUpTimeout = 8f;

    /// <summary>
    /// 5컷 정면 카메라를 보스 ~ 플레이어 거리의 이 비율보다 가깝게 둔다 (플레이어에게 가리지 않게)
    /// </summary>
    private const float ReturnFrontPlayerRatio = 0.6f;

    /// <summary>
    /// 5컷 정면 카메라가 전신을 담으려고 넓힐 수 있는 최대 화각 (도). 더 넓히면 화면이 일그러진다
    /// </summary>
    private const float MaxReturnFrontFov = 70f;

    /// <summary>
    /// 왼손 검날이 몸을 뚫는지 볼 때 손에 쥔 부분으로 빼는 길이와 검날을 따라 확인하는 간격 (m),
    /// 칼끝을 몸 바깥으로 돌릴 때 한 번에 더 돌리는 각도와 최대 각도 (도)
    /// </summary>
    private const float SwordClearGripLength = 0.15f;

    private const float SwordClearSampleSpacing = 0.1f;
    private const float SwordClearStepAngle = 5f;
    private const float SwordClearMaxAngle = 120f;

    /// <summary>
    /// 검 손잡이 가운데 (검 기준 앞, m). 손잡이는 -0.2 ~ 0.12, 코등이는 0.15 ~ 0.3 이다. 왼손 검을 정수로 고쳐 쥘 때 이 자리를 주먹 안에 둔다
    /// </summary>
    private const float SwordGripCenter = -0.03f;

    /// <summary>
    /// 4컷 왼손바닥 가운데 : 손 뼈(손목) → 가운뎃손가락 첫 마디 사이에서 손목 쪽부터 잰 비율과, 손바닥 면에서 손바닥 쪽으로 띄우는 거리 (m).
    /// 모이는 힘·빛·기운 줄기·터짐 VFX 를 손목이 아니라 이 자리에 둔다
    /// </summary>
    private const float PalmCenterRatio = 0.7f;

    private const float PalmSurfaceOffset = 0.03f;

    /// <summary>
    /// 손바닥 가운데에서 생겨날 검의 손잡이 축 쪽으로 VFX 자리를 당기는 비율 (0 = 손바닥 가운데, 1 = 검 축 위)
    /// </summary>
    private const float PalmToSwordBlend = 0.7f;

    /// <summary>
    /// 2-1컷에서 땅 위에 둘 발목 뼈 높이와 발끝 뼈 높이 (m). 선 자세의 발목·발끝 높이쯤
    /// </summary>
    private const float FootGroundHeight = 0.06f;

    private const float ToeGroundHeight = 0.01f;

    /// <summary>
    /// 2-1컷에서 발목이 땅 위 높이(FootGroundHeight)보다 이만큼 더 높아지면 들린 발로 보는 높이 (m)와,
    /// 디딘 발의 들린 앞꿈치를 땅까지 내릴 때 최대로 기울이는 각도 (도)
    /// </summary>
    private const float FootPlantTolerance = 0.05f;

    private const float MaxToeDropAngle = 30f;

    /// <summary>
    /// 2-1컷을 시작할 때 발 높이를 미리 맞추는 횟수. 한 번에 박힌 깊이의 GroundLiftFollow 만큼씩 따라잡는다
    /// </summary>
    private const int FootGroundPresolveCount = 5;

    /// <summary>
    /// 2-1컷에서 다 일어선 뒤 일어나기 동작을 재생하는 빠르기 (원래 빠르기 기준 비율). 클립 뒷부분 (진행도 0.84 ~) 에서 두 발이 튀어 오르기 전에 암전이 덮게 한다
    /// </summary>
    private const float StandSettleSpeedRatio = 0.15f;

    /// <summary>
    /// 2-1컷 다리 클로즈업에서 무릎을 찾지 못할 때 바라볼 높이 (m)
    /// </summary>
    private const float FallbackKneeHeight = 0.45f;

    // 2-1컷에서 땅을 뚫지 않게 볼 발 (왼쪽, 오른쪽 순)
    private static readonly AvatarIKGoal[] FootGoals = { AvatarIKGoal.LeftFoot, AvatarIKGoal.RightFoot };
    private static readonly HumanBodyBones[] FootBones = { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot };
    private static readonly HumanBodyBones[] ToeBones = { HumanBodyBones.LeftToes, HumanBodyBones.RightToes };

    /// <summary>
    /// 2-1컷 카메라가 가리면 돌려 볼 각도 (도, 처음 옆자리 기준)와, 카메라를 가린다고 볼 레이어 (지형·환경·부서지는 물체·장벽)
    /// </summary>
    private static readonly float[] CameraSearchAngles = { 0f, 40f, -40f, 80f, -80f, 120f, -120f, 160f, -160f };

    /// <summary>
    /// 2-1컷 카메라를 돌려 볼 수 있는 최대 각도 (도). 보스 왼쪽 반 바퀴 안에서만 찾아 오른쪽 다리 쪽으로 넘어가지 않게 한다
    /// </summary>
    private const float GetUpCameraMaxSearchAngle = 80f;

    private const int CameraBlockMask = (1 << Layers.Ground) | (1 << Layers.Environment) | (1 << Layers.Destructible) | (1 << Layers.Barrier);

    /// <summary>
    /// 카메라를 가리는 소품으로 볼 메시 범위 상자의 최대 크기 (m). 이보다 큰 건물·바닥은 범위 상자로는 판단하지 않는다
    /// </summary>
    private const float MaxBlockerSize = 12f;

    // 플레이어 프리팹에서 손에 든 검 오브젝트 이름 (그 아래 메시가 검 모양)
    private const string PlayerSwordName = "Sword_OneHand";

    /// <summary>
    /// 플레이어 검 클로즈업에서 카메라를 살짝 위로 올리는 높이, 반짝임이 시선보다 앞서는 정도 (검 길이 비율), 반짝임을 검날 면에서 띄우는 거리 (m)
    /// </summary>
    private const float PlayerSwordCameraLift = 0.06f;

    private const float PlayerSwordGlintLead = 0.15f;
    private const float PlayerSwordGlintOffset = 0.12f;

    /// <summary>
    /// 몸을 일으키며 고개를 들 때 몸·머리·눈이 따라 도는 비율과 고개를 돌릴 수 있는 한계
    /// </summary>
    private const float RiseLookBodyWeight = 0f;

    private const float RiseLookHeadWeight = 1f;
    private const float RiseLookEyesWeight = 0f;
    private const float RiseLookClampWeight = 0.5f;

    /// <summary>
    /// 손을 내려다볼 때 몸·머리·눈이 따라 도는 비율과 고개를 돌릴 수 있는 한계 (0 = 제한 없음, 1 = 돌리지 않음)
    /// </summary>
    private const float HandLookBodyWeight = 0.15f;

    private const float HandLookHeadWeight = 1f;
    private const float HandLookEyesWeight = 0f;
    private const float HandLookClampWeight = 0.4f;

    /// <summary>
    /// 얼굴 빛을 얼굴 앞으로 띄우는 거리 (m). 두건 안쪽만 붉게 비춘다
    /// </summary>
    private const float FaceGlowForward = 0.08f;

    /// <summary>
    /// 검 기운을 검날 가운데에 두는 거리 (검 기준 앞, m)와 상자 축(Y)을 검 축(Z)으로 돌리는 각도
    /// </summary>
    private const float BladeAuraCenter = 0.55f;

    private static readonly Quaternion BladeAuraRotation = Quaternion.Euler(90f, 0f, 0f);

    /// <summary>
    /// 기운 줄기가 시작하는 원본 검날 구간 (검 기준 앞, m), 휘는 높이 (m), 빛 꼬리 점 간격 (m)
    /// </summary>
    private const float TransferBladeStart = 0.25f;

    private const float TransferBladeEnd = 1.1f;
    private const float TransferArcHeight = 0.15f;
    private const float TransferMinVertexDistance = 0.01f;

    /// <summary>
    /// 힘이 터질 때 손바닥 빛이 번쩍이는 배율과 꺼지는 시간 (초)
    /// </summary>
    private const float ChargeGlowFlashMultiplier = 2.5f;

    private const float ChargeGlowFadeDuration = 0.4f;

    /// <summary>
    /// 손바닥 빛이 일렁이는 빠르기와 폭 (0~1)
    /// </summary>
    private const float ChargeGlowFlickerSpeed = 18f;

    private const float ChargeGlowFlickerAmount = 0.35f;

    /// <summary>
    /// 힘이 모일 때 떨림을 다시 거는 길이 (초). 매 프레임 걸어 끊기지 않게 한다
    /// </summary>
    private const float ChargeShakeRefresh = 0.15f;

    /// <summary>
    /// 터지거나 멈춘 VFX 를 지우기까지 기다리는 시간 (초)
    /// </summary>
    private const float EffectCleanupDelay = 2.5f;

    /// <summary>
    /// 애니메이션 전환 시간 (초)
    /// </summary>
    private const float CrossFadeDuration = 0.2f;

    private static readonly int IdleHash = Animator.StringToHash("Idle");
    private static readonly int PhaseHeadTiltHash = Animator.StringToHash("PhaseHeadTilt");
    private static readonly int PhaseHandLookHash = Animator.StringToHash("PhaseHandLook");
    private static readonly int PhaseHandScrapeHash = Animator.StringToHash("PhaseHandScrape");
    private static readonly int PhaseSwordGripHash = Animator.StringToHash("PhaseSwordGrip");
    private static readonly int PhaseStandingUpHash = Animator.StringToHash("PhaseStandingUp");

    // 1컷 (가짜 사망)에서 재생되는 사망 동작 상태 (BossController 의 Die 트리거로 들어간다)
    private static readonly int DeathHash = Animator.StringToHash("Death");

    private BossController _boss;
    private Animator _animator;
    private int _fingerLayer = -1;
    private BossCinematicCamera _camera;
    private BossIntroScreen _screen;
    private Coroutine _routine;

    private Transform _player;
    private PlayerTargeting _playerTargeting;
    private InputActionMap _playerActions;
    private Quaternion _playerFacing;
    private bool _isHoldingPlayerFacing;
    private bool _isTemporaryLockOn;

    // 연출이 만든 VFX·빛. 끊기거나 끝나면 지운다
    private readonly List<GameObject> _spawnedEffects = new List<GameObject>();
    private Light _faceGlow;
    private BossSwordDissolver _leftSwordDissolver;

    // 손 뼈 방향을 IK 목표 방향으로 바꾸는 차이 (아바타마다 고정). 연출을 시작하면 쓰러져 멈춘 자세에서 한 번 잰다
    private Quaternion _leftGoalOffset = Quaternion.identity;
    private Quaternion _rightGoalOffset = Quaternion.identity;
    private bool _hasGoalOffsets;

    // 2컷 : 오른손을 땅에 짚는 IK 세기와 목표 (손목 자리·손 뼈 방향), 그 기준이 되는 짚은 자리·방향
    private float _scrapeWeight;
    private bool _wasScraping;

    // 2컷 끝 : 윗몸을 들어 올리는 정도 (0 = 쓰러진 자세 그대로), 머리 쪽이 들리도록 돌리는 축, 고개를 드는 쪽
    private float _riseWeight;
    private bool _wasRising;
    private Vector3 _riseAxis;
    private Vector3 _riseLookTarget;

    // 2컷 : 손가락·손바닥이 땅을 뚫지 않게 손을 들어 올리는 높이 (지난 프레임 자세로 맞춘다)
    private float _scrapeGroundLift;
    private Vector3 _scrapeHandPosition;
    private Quaternion _scrapeHandRotation;
    private Vector3 _scrapePlant;
    private Vector3 _scrapeOutward;
    private Quaternion _scrapePalmDown;
    private Vector3 _scrapeShoulder;
    private Vector3 _scrapeElbow;
    private float _scrapeElbowLift;
    private Vector3 _scrapeArmDirection;
    private Vector3 _scrapeAway;

    // 2컷 : 오른손에서 떨어뜨려 땅에 눕혀 둔 검과, 되돌릴 원래 자리
    private Transform _rightSword;
    private bool _isRightSwordDropped;
    private Vector3 _droppedSwordPosition;
    private Quaternion _droppedSwordRotation;
    private Vector3 _rightSwordLocalPosition;
    private Quaternion _rightSwordLocalRotation;

    // 1컷 (가짜 사망) : 쓰러지는 손이 땅에 닿아 멈추길 기다렸다가 검을 놓는 코루틴과, 손에서 땅까지 떨어지는 중인 검의 처음 자리
    private Coroutine _fakeDeathRoutine;
    private Transform _swordDropHand;
    private bool _isRightSwordFalling;
    private float _swordFallElapsed;
    private Vector3 _swordFallStartPosition;
    private Quaternion _swordFallStartRotation;

    // 3·4컷 : 오른손 검을 드는 IK 세기와, 내려 든 자세(0) → 왼손 옆에 나란히 든 자세(1) 사이
    private float _swordHoldWeight;
    private bool _wasHoldingSword;
    private float _swordShowBlend;

    // 4컷 : 정수로 고쳐 쥐고 몸을 뚫지 않게 돌릴 왼손 검과, 되돌릴 원래(역수) 자리·방향
    private Transform _leftSwordGrip;
    private Vector3 _leftSwordGripPosition;
    private Quaternion _leftSwordGripRotation;

    // 2-1컷 : 발이 땅을 뚫지 않게 발목을 들어 올리는 높이와 발끝을 드는 각도·축 (왼쪽, 오른쪽 순. 지난 프레임 자세로 맞춘다)
    private bool _isGroundingFeet;
    private bool _wasGroundingFeet;
    private readonly float[] _footLift = new float[2];
    private readonly float[] _footPitch = new float[2];
    private readonly Vector3[] _footPitchAxis = { Vector3.right, Vector3.right };

    // 4컷에서 왼손을 들고 내려다보는 IK 세기 (0 = 애니메이션 그대로)
    private float _handPoseWeight;
    private bool _wasPosingHand;

    // 화면이 순간 좁아지는 각도 (매 프레임 줄어든다)
    private float _fovKick;

    // 4컷에서 힘이 터질 때 느리게 하는 동안인지와, 되돌릴 원래 시간 배율
    private bool _isSlowMotion;
    private float _timeScaleBeforeSlow = 1f;

    // 연출 매니저에 맡긴 재생 요청과, 연출이 끝나면 부를 BossController 콜백
    private BossCinematicRequest _request;
    private System.Action _onFinished;

    // 1컷(쓰러져 있는 시간). BossController 가 이만큼 기다린 뒤 Request 를 부른다
    public float FakeDeathDuration => _fakeDeathDuration;

    public bool IsPlaying { get; private set; }

    private void Awake()
    {
        _boss = GetComponent<BossController>();
        _animator = GetComponent<Animator>();
        _fingerLayer = _animator.GetLayerIndex(FingerLayerName);
    }

    // 연출 도중 꺼지면 바꿔 둔 것을 모두 되돌린다
    private void OnDisable()
    {
        Stop();
    }

    private void LateUpdate()
    {
        // 애니메이션이 손을 움직인 뒤에 검 자리를 덮어쓴다 (1컷 가짜 사망부터 2-1컷에서 손에 돌려줄 때까지)
        UpdateDroppedSword();

        if (!IsPlaying) return;

        // 조작을 막아도 플레이어 스크립트가 제자리에서 몸을 돌릴 수 있어, 보스를 바라보게 붙잡아 둔다
        if (_isHoldingPlayerFacing && _player != null)
            _player.rotation = _playerFacing;

        UpdateScrapeGroundLift();
        UpdateFootGrounding();
        PoseLeftSwordGrip();

        if (_camera != null)
            _camera.Apply();
    }

    // 왼손을 들고 있는 만큼, 역수로 쥔 왼손 검을 주먹 모양에 맞춰 정수로 고쳐 쥔다 (손잡이 가운데는 주먹 안에 그대로). 애니메이션이 손을 움직인 뒤에 부른다
    private void PoseLeftSwordGrip()
    {
        if (_leftSwordGrip == null) return;

        _leftSwordGrip.SetLocalPositionAndRotation(_leftSwordGripPosition, _leftSwordGripRotation);

        if (_handPoseWeight > 0f && TryGetLeftForwardGrip(out Quaternion forwardGrip))
        {
            // 원래(역수) 쥔 자리에서 손잡이 가운데가 주먹 안에 있으니, 그 점을 축으로 돌린다
            Vector3 gripCenter = Vector3.forward * (SwordGripCenter * _leftSwordGrip.lossyScale.z);
            Vector3 fist = _leftSwordGrip.position + _leftSwordGrip.rotation * gripCenter;
            var rotation = Quaternion.Slerp(_leftSwordGrip.rotation, forwardGrip, _handPoseWeight);
            _leftSwordGrip.SetPositionAndRotation(fist - rotation * gripCenter, rotation);
        }

        KeepLeftSwordOutOfBody();
    }

    // 왼손 주먹 모양대로 정수로 쥔 검 방향 : 칼끝은 새끼손가락 → 집게손가락 쪽(엄지 쪽)으로 나오고, 칼날은 손등 → 손가락 끝 방향을 향한다
    private bool TryGetLeftForwardGrip(out Quaternion rotation)
    {
        rotation = Quaternion.identity;

        if (!_animator.isHuman) return false;

        Transform hand = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
        Transform index = _animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
        Transform middle = _animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
        Transform little = _animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal);

        if (hand == null || index == null || middle == null || little == null) return false;

        Vector3 blade = index.position - little.position;
        var edge = Vector3.ProjectOnPlane(middle.position - hand.position, blade);

        if (blade.sqrMagnitude <= Mathf.Epsilon || edge.sqrMagnitude <= Mathf.Epsilon) return false;

        rotation = Quaternion.LookRotation(blade, edge);
        return true;
    }

    // 역수로 쥔 검날이 몸통(엉덩이 ~ 머리)을 뚫으면, 손잡이를 축으로 칼끝을 몸 바깥쪽으로 뚫지 않을 만큼만 돌린다.
    // 5컷 전투 준비 자세처럼 팔을 몸 앞으로 모으는 동작에서 칼날이 몸을 관통하지 않게 한다
    private void KeepLeftSwordOutOfBody()
    {
        if (!_animator.isHuman || !_leftSwordGrip.gameObject.activeInHierarchy) return;

        Transform hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
        Transform head = _animator.GetBoneTransform(HumanBodyBones.Head);

        if (hips == null || head == null) return;

        Vector3 axisStart = hips.position;
        Vector3 axisEnd = head.position;
        Vector3 grip = _leftSwordGrip.position;
        Vector3 blade = _leftSwordGrip.forward;

        if (!IsBladeInBody(grip, blade, axisStart, axisEnd)) return;

        // 몸 축에서 손잡이 쪽 바깥 (손이 몸 축 위에 있으면 보스 앞쪽)
        Vector3 away = grip - ClosestPointOnSegment(axisStart, axisEnd, grip);

        if (away.sqrMagnitude <= Mathf.Epsilon)
            away = Flatten(transform.forward);

        away.Normalize();
        Vector3 cleared = blade;

        for (float angle = SwordClearStepAngle; angle <= SwordClearMaxAngle; angle += SwordClearStepAngle)
        {
            cleared = Vector3.RotateTowards(blade, away, angle * Mathf.Deg2Rad, 0f);

            if (!IsBladeInBody(grip, cleared, axisStart, axisEnd)) break;
        }

        _leftSwordGrip.rotation = Quaternion.FromToRotation(blade, cleared) * _leftSwordGrip.rotation;
    }

    // 손잡이에서 blade 방향으로 뻗은 검날 (손에 쥔 부분은 빼고) 이 몸통 캡슐 안으로 들어가는지
    private bool IsBladeInBody(Vector3 grip, Vector3 blade, Vector3 axisStart, Vector3 axisEnd)
    {
        float radiusSqr = _leftSwordBodyRadius * _leftSwordBodyRadius;

        for (float s = SwordClearGripLength; s <= _leftSwordBladeLength; s += SwordClearSampleSpacing)
        {
            Vector3 point = grip + blade * s;

            if ((point - ClosestPointOnSegment(axisStart, axisEnd, point)).sqrMagnitude < radiusSqr) return true;
        }

        return false;
    }

    private static Vector3 ClosestPointOnSegment(Vector3 start, Vector3 end, Vector3 point)
    {
        Vector3 segment = end - start;
        float t = Mathf.Clamp01(Vector3.Dot(point - start, segment) / Mathf.Max(segment.sqrMagnitude, Mathf.Epsilon));
        return start + segment * t;
    }

    private void BeginLeftSwordGrip(Transform sword)
    {
        if (_leftSwordGrip != null) return;

        _leftSwordGrip = sword;
        _leftSwordGripPosition = sword.localPosition;
        _leftSwordGripRotation = sword.localRotation;
    }

    private void RestoreLeftSwordGrip()
    {
        if (_leftSwordGrip != null)
            _leftSwordGrip.SetLocalPositionAndRotation(_leftSwordGripPosition, _leftSwordGripRotation);

        _leftSwordGrip = null;
    }

    // 2-1컷 : 애니메이션·IK 가 끝난 자세에서 발목·발끝이 땅에 박힌 만큼 다음 프레임에 발을 들어 올리고 발끝을 든다.
    // 떠 있으면 천천히 원래대로 돌린다 (디딘 발은 땅에 붙어 있게)
    private void UpdateFootGrounding()
    {
        if (!_isGroundingFeet || !_animator.isHuman) return;

        for (int i = 0; i < FootBones.Length; i++)
        {
            Transform foot = _animator.GetBoneTransform(FootBones[i]);
            Transform toe = _animator.GetBoneTransform(ToeBones[i]);

            if (foot == null) continue;

            float footDeficit = FindGroundHeight(foot.position) + FootGroundHeight - foot.position.y;
            _footLift[i] = Mathf.Max(0f, _footLift[i] + footDeficit * GroundLiftFollow);

            // 발목이 땅 가까이 있으면 디딘 발로 본다 (1 = 디딤, 0 = 들림). 디딘 발은 들린 앞꿈치를 땅까지 내린다
            float planted = 1f - Mathf.Clamp01(-footDeficit / FootPlantTolerance);

            if (toe == null) continue;

            Vector3 toeVector = toe.position - foot.position;
            float length = toeVector.magnitude;

            if (length <= Mathf.Epsilon) continue;

            // 발끝이 땅에 닿으려면 발목 → 발끝이 기울어야 하는 각도와 지금 각도의 차이만큼 발끝을 들거나 내린다.
            // 박힌 발끝은 언제나 들고, 뜬 발끝은 디딘 발일 때만 (최대 MaxToeDropAngle 까지) 내린다. 들린 발은 원래 각도로 돌아온다
            float toeHeight = FindGroundHeight(toe.position) + ToeGroundHeight - foot.position.y;
            float current = Mathf.Asin(Mathf.Clamp(toeVector.y / length, -1f, 1f));
            float needed = Mathf.Asin(Mathf.Clamp(toeHeight / length, -1f, 1f));
            _footPitch[i] = Mathf.Max(-MaxToeDropAngle * planted, _footPitch[i] + (needed - current) * Mathf.Rad2Deg * GroundLiftFollow);

            var axis = Vector3.Cross(toeVector, Vector3.up);

            if (axis.sqrMagnitude > Mathf.Epsilon)
                _footPitchAxis[i] = axis.normalized;
        }
    }

    private void ApplyFootGroundIK()
    {
        _wasGroundingFeet = _isGroundingFeet;
        float weight = _isGroundingFeet ? 1f : 0f;

        for (int i = 0; i < FootGoals.Length; i++)
        {
            AvatarIKGoal goal = FootGoals[i];
            _animator.SetIKPositionWeight(goal, weight);
            _animator.SetIKRotationWeight(goal, weight);

            if (weight <= 0f) continue;

            _animator.SetIKPosition(goal, _animator.GetIKPosition(goal) + Vector3.up * _footLift[i]);
            _animator.SetIKRotation(goal, Quaternion.AngleAxis(_footPitch[i], _footPitchAxis[i]) * _animator.GetIKRotation(goal));
        }
    }

    private void BeginFootGrounding()
    {
        _isGroundingFeet = true;
        System.Array.Clear(_footLift, 0, _footLift.Length);
        System.Array.Clear(_footPitch, 0, _footPitch.Length);
        _footPitchAxis[0] = _footPitchAxis[1] = Vector3.right;
    }

    // 2컷 : 오른손을 땅에 짚게 하고, 3·4컷 : 오른손 검을 내려 들거나 나란히 들고, 4컷 : 왼손을 가슴 앞으로 들어 내려다보게 한다.
    // 세기가 0 이 되는 프레임에 한 번 더 불러 IK 를 끈다
    private void OnAnimatorIK(int layerIndex)
    {
        if (layerIndex != 0 || !_animator.isHuman) return;

        if (IsPlaying && !_hasGoalOffsets)
            MeasureGoalOffsets();

        if (_scrapeWeight > 0f || _wasScraping)
            ApplyScrapeIK();

        if (_riseWeight > 0f || _wasRising)
            ApplyRiseIK();

        if (_swordHoldWeight > 0f || _wasHoldingSword)
            ApplySwordHoldIK();

        if (_handPoseWeight > 0f || _wasPosingHand)
            ApplyHandLookIK();

        if (_isGroundingFeet || _wasGroundingFeet)
            ApplyFootGroundIK();
    }

    // 뼈 자세(지난 프레임)와 IK 목표(이번 프레임)가 같아야 하므로, 아직 IK 를 걸지 않은 쓰러져 멈춘 자세에서 잰다
    private void MeasureGoalOffsets()
    {
        Transform left = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
        Transform right = _animator.GetBoneTransform(HumanBodyBones.RightHand);

        if (left == null || right == null) return;

        _leftGoalOffset = Quaternion.Inverse(left.rotation) * _animator.GetIKRotation(AvatarIKGoal.LeftHand);
        _rightGoalOffset = Quaternion.Inverse(right.rotation) * _animator.GetIKRotation(AvatarIKGoal.RightHand);
        _hasGoalOffsets = true;
    }

    // 쓰러진 자세의 몸통을 띄우고 머리 쪽이 들리게 세운다 (짚은 손은 IK 로 땅에 남아 팔로 버티는 모양이 된다). 고개는 카메라 쪽으로 든다
    private void ApplyRiseIK()
    {
        _wasRising = _riseWeight > 0f;

        if (_riseWeight > 0f)
        {
            _animator.bodyPosition += Vector3.up * (_riseLift * _riseWeight);
            _animator.bodyRotation = Quaternion.AngleAxis(_riseAngle * _riseWeight, _riseAxis) * _animator.bodyRotation;
        }

        _animator.SetLookAtWeight(_riseHeadLookWeight * _riseWeight, RiseLookBodyWeight, RiseLookHeadWeight, RiseLookEyesWeight, RiseLookClampWeight);
        _animator.SetLookAtPosition(_riseLookTarget);
    }

    // 애니메이션·IK 가 끝난 자세에서 손가락 끝·마디·손바닥 중 땅에 가장 깊이 박힌 만큼 다음 프레임에 손을 들어 올린다.
    // 모두 떠 있으면 가장 낮은 곳이 땅에 닿을 때까지 천천히 내린다 (손이 땅에 붙어 있게)
    private void UpdateScrapeGroundLift()
    {
        if (_scrapeWeight <= 0f || !_animator.isHuman)
        {
            _scrapeGroundLift = 0f;
            return;
        }

        float deficit = float.MinValue;

        foreach (HumanBodyBones[] finger in RightFingerBones)
        {
            foreach (HumanBodyBones bone in finger)
            {
                Transform joint = _animator.GetBoneTransform(bone);

                if (joint != null)
                    deficit = Mathf.Max(deficit, GetGroundDeficit(joint.position));
            }

            // 끝마디 뼈 자리는 마디 시작이라, 앞 마디에서 이어지는 방향으로 손가락 끝을 어림한다
            Transform tip = _animator.GetBoneTransform(finger[finger.Length - 1]);
            Transform middle = _animator.GetBoneTransform(finger[finger.Length - 2]);

            if (tip != null && middle != null)
                deficit = Mathf.Max(deficit, GetGroundDeficit(tip.position + (tip.position - middle.position).normalized * FingertipLength));
        }

        Transform hand = _animator.GetBoneTransform(HumanBodyBones.RightHand);

        if (hand != null)
            deficit = Mathf.Max(deficit, GetGroundDeficit(hand.position));

        if (deficit == float.MinValue) return;

        _scrapeGroundLift = Mathf.Max(0f, _scrapeGroundLift + deficit * GroundLiftFollow);
    }

    // point 가 땅(+ 여유) 아래로 들어간 깊이 (떠 있으면 음수)
    private float GetGroundDeficit(Vector3 point)
    {
        return FindGroundHeight(point) + GroundClearance - point.y;
    }

    private void ApplyScrapeIK()
    {
        _wasScraping = _scrapeWeight > 0f;

        _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, _scrapeWeight);
        // 손가락이 땅을 뚫지 않게 드는 높이는 여기서 더한다. 2컷 전 암전 동안에도 손에 바로 반영되어, 들 높이가 쌓이기만 하다가 컷이 시작할 때 손이 위로 튀지 않는다
        _animator.SetIKPosition(AvatarIKGoal.RightHand, _scrapeHandPosition + Vector3.up * _scrapeGroundLift);
        _animator.SetIKRotationWeight(AvatarIKGoal.RightHand, _scrapeWeight);
        _animator.SetIKRotation(AvatarIKGoal.RightHand, _scrapeHandRotation * _rightGoalOffset);

        // 손을 끌어당겨도 팔꿈치가 들려 카메라 쪽으로 솟지 않게 쓰러진 자리 바닥 쪽으로 굽힌다
        _animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, _scrapeWeight);
        _animator.SetIKHintPosition(AvatarIKHint.RightElbow, _scrapeElbow + Vector3.up * _scrapeElbowLift);
    }

    // 오른손을 허벅지 옆으로 내려 칼끝이 아래·뒤를 향하게 하거나(0), 왼손 옆에 나란히 들어 앞을 향하게 한다(1) (검 축 = 검 오브젝트 앞쪽)
    private void ApplySwordHoldIK()
    {
        _wasHoldingSword = _swordHoldWeight > 0f;

        Transform chest = _animator.GetBoneTransform(HumanBodyBones.Chest);
        Transform hand = _animator.GetBoneTransform(HumanBodyBones.RightHand);

        if (chest == null || hand == null) return;

        Quaternion basis = GetBodyBasis();
        var handOffset = Vector3.Lerp(_swordHandRestOffset, _swordHandShowOffset, _swordShowBlend);
        var elbowOffset = Vector3.Lerp(_swordElbowHintOffset, _swordShowElbowHintOffset, _swordShowBlend);
        var bladeDirection = Vector3.Slerp(_swordRestDirection.normalized, _swordShowDirection.normalized, _swordShowBlend);

        _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, _swordHoldWeight);
        _animator.SetIKPosition(AvatarIKGoal.RightHand, chest.position + basis * handOffset);
        _animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, _swordHoldWeight);
        _animator.SetIKHintPosition(AvatarIKHint.RightElbow, chest.position + basis * elbowOffset);

        if (_rightSword == null || !_hasGoalOffsets) return;

        // 지난 프레임의 손·검 방향 차이로 손을 돌린다
        Quaternion handRotation = Quaternion.FromToRotation(_rightSword.forward, basis * bladeDirection) * hand.rotation;
        _animator.SetIKRotationWeight(AvatarIKGoal.RightHand, _swordHoldWeight);
        _animator.SetIKRotation(AvatarIKGoal.RightHand, handRotation * _rightGoalOffset);
    }

    private void ApplyHandLookIK()
    {
        _wasPosingHand = _handPoseWeight > 0f;

        Transform chest = _animator.GetBoneTransform(HumanBodyBones.Chest);

        if (chest == null) return;

        Quaternion basis = GetBodyBasis();
        Vector3 handTarget = chest.position + basis * _handHoldOffset;

        // 두 손을 함께 들면 두 손 사이를 내려다본다
        Vector3 bothHands = chest.position + basis * ((_handHoldOffset + _swordHandShowOffset) * 0.5f);
        var lookTarget = Vector3.Lerp(handTarget, bothHands, _swordShowBlend);

        _animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, _handPoseWeight);
        _animator.SetIKPosition(AvatarIKGoal.LeftHand, handTarget);
        _animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, _handPoseWeight);
        _animator.SetIKHintPosition(AvatarIKHint.LeftElbow, chest.position + basis * _elbowHintOffset);
        _animator.SetLookAtWeight(_handPoseWeight, HandLookBodyWeight, HandLookHeadWeight, HandLookEyesWeight, HandLookClampWeight);
        _animator.SetLookAtPosition(lookTarget);
    }

    // 1컷이 끝난 뒤(암전부터) 연출을 연출 매니저에 맡긴다. 끝나거나 끊기면 onFinished 를 부른다
    public void Request(System.Action onFinished)
    {
        if (_request != null) return;

        _onFinished = onFinished;
        _request = new BossCinematicRequest(nameof(BossPhaseCinematic), Play, Skip);
        _request.Submit();
    }

    // 연출 매니저가 차례를 주면 연출을 시작한다. 끝나면 IsPlaying 이 false 가 된다
    private void Play()
    {
        if (IsPlaying) return;

        IsPlaying = true;
        _hasGoalOffsets = false;

        var rightTrail = BossSwordTrail.FindRightHand(transform);
        _rightSword = (rightTrail != null) ? rightTrail.transform : null;
        _routine = StartCoroutine(PlayRoutine());
    }

    // 연출을 끊고 화면·카메라·플레이어를 되돌린다 (보스가 꺼지거나 전환이 취소될 때)
    public void Stop()
    {
        StopFakeDeath();

        if (_routine != null)
        {
            StopCoroutine(_routine);
            _routine = null;
        }

        if (IsPlaying)
        {
            Finish();
            return;
        }

        // 차례를 기다리던 중이면 요청만 거둔다
        RestoreRightSword();
        CompleteRequest();
    }

    // 연출 매니저가 건너뛰면 남은 컷을 멈추고, 연출이 끝났을 때의 2페이즈 모습(왼손 검 · 얼굴 VFX · 대기 자세)으로 맞춘 뒤 끝낸다
    private void Skip()
    {
        if (!IsPlaying) return;

        StopAllCoroutines();
        _routine = null;
        _fakeDeathRoutine = null;
        FadeOutCinematicSounds();

        // 첫 암전이 덮이기 전에 건너뛰었으면 전투 시작 자리로 옮기는 일이 아직 안 됐다
        if (_camera == null)
            MoveToBattleStart();

        // 2-1컷처럼 가짜 사망으로 바닥에 눕혀 둔 몸(루트)을 되돌려 바닥 따라가기를 다시 켜고, 전투 시작 자리에 세운다
        _boss.StandAtFallenBody();
        StandAtBattleStart();

        _boss.ShowLeftHandSword(false);
        _boss.ShowFaceEffect();
        _animator.CrossFadeInFixedTime(IdleHash, 0f);

        Finish();
    }

    // 연출 매니저에 끝났다고 알리고 BossController 에 돌려준다
    private void CompleteRequest()
    {
        BossCinematicRequest request = _request;
        _request = null;
        request?.Complete();

        System.Action onFinished = _onFinished;
        _onFinished = null;
        onFinished?.Invoke();
    }

    // 1컷 (가짜 사망) : BossController 가 쓰러지는 동작을 시작할 때 부른다.
    // 무릎 꿇은 자세에서 앞으로 엎어지기 시작하면 검을 놓아, 엎어지는 손을 따라 2컷에서 검이 놓여 있을 자리(손 앞쪽 땅)로 떨어뜨린다
    public void BeginFakeDeath()
    {
        StopFakeDeath();

        var rightTrail = BossSwordTrail.FindRightHand(transform);
        _rightSword = (rightTrail != null) ? rightTrail.transform : null;
        _fakeDeathRoutine = StartCoroutine(ReleaseSwordWhileFalling());
    }

    private void StopFakeDeath()
    {
        if (_fakeDeathRoutine == null) return;

        StopCoroutine(_fakeDeathRoutine);
        _fakeDeathRoutine = null;
    }

    // 사망 동작이 정해 둔 만큼 진행되면 (오래 걸리면 그냥) 검을 놓는다
    private IEnumerator ReleaseSwordWhileFalling()
    {
        Transform hand = _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.RightHand) : null;

        if (hand == null || _rightSword == null || _isRightSwordDropped)
        {
            _fakeDeathRoutine = null;
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < _swordReleaseTimeout && !IsStateFinished(DeathHash, _swordReleaseProgress))
        {
            yield return null;
            elapsed += Time.deltaTime;
        }

        _swordFallStartPosition = _rightSword.position;
        _swordFallStartRotation = _rightSword.rotation;
        _swordDropHand = hand;
        DropRightSword(hand);
        _swordFallElapsed = 0f;
        _isRightSwordFalling = true;
        _fakeDeathRoutine = null;
    }

    // 놓은 검을 땅에 눕혀 둔 자리에 둔다.
    // 막 놓았다면 앞으로 던져지듯 포물선을 그리며 떨어지는데, 그동안 엎어지는 손을 따라 놓일 자리를 다시 잡아 몸이 땅에 닿을 때 손 앞쪽에 눕는다
    private void UpdateDroppedSword()
    {
        if (!_isRightSwordDropped || _rightSword == null) return;

        if (!_isRightSwordFalling)
        {
            _rightSword.SetPositionAndRotation(_droppedSwordPosition, _droppedSwordRotation);
            return;
        }

        if (_swordDropHand != null)
            GetDroppedSwordPose(_swordDropHand, out _droppedSwordPosition, out _droppedSwordRotation);

        _swordFallElapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(_swordFallElapsed / _swordFallDuration);
        float travel = SmoothStep01(progress);
        float hop = _swordDropHopHeight * 4f * progress * (1f - progress); // 포물선 4h·t·(1-t)
        _rightSword.SetPositionAndRotation(
            Vector3.Lerp(_swordFallStartPosition, _droppedSwordPosition, travel) + Vector3.up * hop,
            Quaternion.Slerp(_swordFallStartRotation, _droppedSwordRotation, travel));

        if (progress < 1f) return;

        // 땅에 닿는 순간 흙먼지가 인다
        _isRightSwordFalling = false;
        SpawnEffect(_plantDustPrefab, _droppedSwordPosition, Quaternion.identity, null, _swordLandDustScale);
    }

    private IEnumerator PlayRoutine()
    {
        _screen = new BossIntroScreen();
        _cinematicSounds.Clear();

        // 첫 암전 동안 : 조작을 막고 HUD 를 숨기고, 연출 카메라와 레터박스를 켠 뒤 축 늘어진 손을 땅에 눕혀 둔다
        yield return Blackout(BeginCinematicView);
        StartShotSounds(_scrapeShotSounds);
        yield return ScrapeShot();

        // 모든 컷 사이에 암전을 넣는다 (컷 준비는 암전이 걷히기 시작할 때 각 컷이 맨 처음에 한다)
        yield return Blackout(null);
        StartShotSounds(_getUpShotSounds);
        yield return GetUpShot();

        yield return Blackout(null);
        StartShotSounds(_playerSwordShotSounds);
        yield return PlayerSwordShot();

        yield return Blackout(null);
        StartShotSounds(_faceShotSounds);
        yield return FaceShot();

        yield return Blackout(PrepareHandLookInBlack);
        StartShotSounds(_handLookShotSounds);
        yield return HandLookShot();

        yield return Blackout(null);
        StartShotSounds(_returnShotSounds);
        yield return ReturnShot();

        _routine = null;
        Finish();
    }

    // 컷이 시작될 때 부른다. 컷 효과음을 정해 둔 시간마다 낸다 (게임 시간 기준이라 느린 연출이면 그만큼 늦게 난다)
    private void StartShotSounds(ShotSound[] sounds)
    {
        if (sounds == null || sounds.Length == 0) return;

        StartCoroutine(PlayShotSounds(sounds));
    }

    private IEnumerator PlayShotSounds(ShotSound[] sounds)
    {
        float lastDelay = 0f;

        foreach (ShotSound sound in sounds)
        {
            lastDelay = Mathf.Max(lastDelay, sound.Delay);
        }

        float previous = float.NegativeInfinity;
        float elapsed = 0f;

        while (true)
        {
            // 지난 프레임 뒤부터 지금까지 시간이 된 소리를 낸다 (순서와 상관없이 한 번씩)
            foreach (ShotSound sound in sounds)
            {
                if (sound.Delay > previous && sound.Delay <= elapsed)
                    PlayCinematicSound(sound.Cue);
            }

            if (elapsed >= lastDelay) yield break;

            previous = elapsed;
            yield return null;
            elapsed += Time.deltaTime;
        }
    }

    // 연출 효과음은 연출 카메라가 보는 장면에 맞춘 2D 소리라 자리와 상관없이 같은 크기로 들린다 (큐의 Spatial Blend 0)
    private void PlayCinematicSound(SoundCue cue)
    {
        SoundHandle handle = BossSound.Play(cue, transform.position);

        if (handle.IsPlaying)
            _cinematicSounds.Add(handle);
    }

    // 건너뛰면 남은 연출 효과음(숨소리 · 사슬처럼 긴 소리)을 줄여 끈다
    private void FadeOutCinematicSounds()
    {
        foreach (SoundHandle handle in _cinematicSounds)
        {
            handle.Stop(_skipSoundFadeTime);
        }

        _cinematicSounds.Clear();
    }

    // 화면을 검게 덮고 onBlack 을 부른 뒤 잠시 머물렀다가 다시 밝히기 시작한다 (밝아지는 동안 다음 컷이 돈다)
    private IEnumerator Blackout(System.Action onBlack)
    {
        yield return Fade(0f, 1f, _blackoutFadeOut);

        onBlack?.Invoke();
        yield return new WaitForSeconds(_blackoutHold);

        StartCoroutine(Fade(1f, 0f, _blackoutFadeIn));
    }

    private void BeginCinematicView()
    {
        MoveToBattleStart();
        LockPlayer();
        _screen.HideHud();
        _screen.SetLetterbox(_letterboxHeight);
        _camera = new BossCinematicCamera(_handheldAmplitude, _handheldFrequency);
        PrepareScrape();
    }

    // 첫 암전 동안 : 쓰러진 보스와 떨어뜨린 검을 함께 1페이즈 전투를 시작한 자리 (등장 연출이 끝난 자리) · 방향으로 옮기고,
    // 플레이어도 그때 자리에 세운다. 어디서 쓰러졌든 같은 자리에서 연출을 찍는다
    private void MoveToBattleStart()
    {
        if (!_startAtBattleStart || !_boss.TryGetBattleStart(out BossBattleStart battleStart)) return;

        // 몸에 대한 검의 자리 · 방향을 그대로 둔 채 함께 옮긴다. 아직 떨어지는 중이면 놓일 자리에 바로 눕힌다.
        // 옮긴 자리는 땅 높이·기울기가 달라 그대로 두면 검이 뜨거나 묻히므로, 옮긴 자리의 땅에 다시 눕힌다
        Vector3 bossPosition = GetStageBossPosition(battleStart);
        Quaternion turn = battleStart.BossRotation * Quaternion.Inverse(transform.rotation);
        bool movesSword = _isRightSwordDropped && _rightSword != null;
        Vector3 movedSwordPosition = movesSword ? bossPosition + turn * (_droppedSwordPosition - transform.position) : Vector3.zero;
        Vector3 movedBlade = movesSword ? Flatten(turn * _droppedSwordRotation * Vector3.forward) : Vector3.zero;

        transform.SetPositionAndRotation(bossPosition, battleStart.BossRotation);

        // 땅을 못 찾으면 보스 발 높이를 쓰므로, 보스를 먼저 옮긴 뒤 검을 눕힌다
        if (movesSword)
        {
            _isRightSwordFalling = false;

            if (movedBlade.sqrMagnitude <= Mathf.Epsilon)
                movedBlade = Flatten(battleStart.BossRotation * Vector3.forward);

            FitDroppedSwordToGround(movedSwordPosition, movedBlade, out _droppedSwordPosition, out _droppedSwordRotation);
            _rightSword.SetPositionAndRotation(_droppedSwordPosition, _droppedSwordRotation);
        }

        MovePlayerToBattleStart(battleStart);
    }

    // 플레이어를 1페이즈 전투를 시작한 자리 · 방향에 세운다 (이동 속도 · 떨어지는 속도도 비운다)
    private void MovePlayerToBattleStart(in BossBattleStart battleStart)
    {
        if (!battleStart.HasPlayer) return;

        PlayerController player = FindFirstObjectByType<PlayerController>();

        if (player == null) return;

        if (player.TryGetComponent(out PlayerMovement movement))
        {
            movement.Teleport(battleStart.PlayerPosition, battleStart.PlayerRotation);
        }
        else
        {
            // CharacterController 가 켜져 있으면 순간 이동이 무시되므로 잠깐 끈다
            CharacterController controller = player.GetComponent<CharacterController>();
            bool wasControllerEnabled = controller != null && controller.enabled;

            if (wasControllerEnabled)
                controller.enabled = false;

            player.transform.SetPositionAndRotation(battleStart.PlayerPosition, battleStart.PlayerRotation);

            if (wasControllerEnabled)
                controller.enabled = true;
        }
    }

    // 2-1컷 시작 (암전 뒤) : 쓰러진 몸 자리에서 일어나던 보스를 1페이즈 전투를 시작한 자리에 세운다.
    // 이후 3 · 4 · 5컷과 2페이즈 전투가 모두 이 자리에서 이어진다 (플레이어는 첫 암전 때 이미 그때 자리에 서 있다)
    private void StandAtBattleStart()
    {
        if (!_startAtBattleStart || !_boss.TryGetBattleStart(out BossBattleStart battleStart)) return;

        transform.position = GetStageBossPosition(battleStart);
    }

    // 연출 · 2페이즈 시작 때 보스를 둘 자리. 정해 둔 자리가 있으면 그 자리 (높이는 땅에 맞춘다), 없으면 전투를 시작한 자리
    private Vector3 GetStageBossPosition(in BossBattleStart battleStart)
    {
        if (!_useBossStagePosition) return battleStart.BossPosition;

        Vector3 position = _bossStagePosition;
        var ray = new Ray(position + Vector3.up * StageGroundProbeHeight, Vector3.down);

        if (Physics.Raycast(ray, out RaycastHit hit, StageGroundProbeDistance, StageGroundMask, QueryTriggerInteraction.Ignore))
            position.y = hit.point.y;

        return position;
    }

    // 2컷 준비 (암전 동안) : 오른손에 쥐었던 검을 옆 땅에 눕히고, 손을 펼쳐 손바닥이 땅에 닿게 축 늘어뜨려 둔다
    private void PrepareScrape()
    {
        Transform hand = _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
        Transform forearm = _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.RightLowerArm) : null;
        Transform upperArm = _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.RightUpperArm) : null;

        if (hand == null || forearm == null || upperArm == null) return;

        // 팔뚝이 뻗은 쪽 (손가락이 향할 쪽, 손목이 옆으로 꺾이지 않게)
        _scrapeOutward = Flatten(hand.position - forearm.position);

        if (_scrapeOutward.sqrMagnitude <= Mathf.Epsilon)
            _scrapeOutward = Flatten(transform.forward);

        _scrapePlant = hand.position - _scrapeOutward * _plantPullIn;
        _scrapePlant.y = FindGroundHeight(_scrapePlant) + _palmHeight;
        _scrapePalmDown = GetPalmDownRotation(hand, _scrapeOutward);
        _scrapeShoulder = upperArm.position;
        _scrapeArmDirection = Flatten(_scrapePlant - _scrapeShoulder);

        if (_scrapeArmDirection.sqrMagnitude <= Mathf.Epsilon)
            _scrapeArmDirection = _scrapeOutward;

        // 팔에서 몸(엉덩이) 반대쪽 바깥. 카메라는 이쪽에서 찍어 망토가 손을 가리지 않게 한다
        _scrapeAway = Vector3.Cross(Vector3.up, _scrapeArmDirection);
        Transform hips = _animator.GetBoneTransform(HumanBodyBones.Hips);

        if (hips != null && Vector3.Dot(hips.position - _scrapeShoulder, _scrapeAway) > 0f)
            _scrapeAway = -_scrapeAway;

        // 손을 끌어당길 때 팔꿈치가 카메라 쪽(바깥)으로 솟지 않게 몸 쪽 바닥으로 굽힌다
        _scrapeElbow = forearm.position - _scrapeAway * ElbowHintInward;
        _scrapeElbow.y = FindGroundHeight(_scrapeElbow) + ElbowHintHeight;

        DropRightSword(hand);

        if (_fingerLayer >= 0)
        {
            _animator.Play(PhaseHandScrapeHash, _fingerLayer, 0f);
            _animator.SetLayerWeight(_fingerLayer, 1f);
        }

        _scrapeWeight = 1f;
        _scrapeGroundLift = 0f;
        _scrapeElbowLift = 0f;
        _scrapeHandPosition = _scrapePlant;
        _scrapeHandRotation = _scrapePalmDown;
    }

    // 쥐고 있던 검을 손잡이가 손가락에 걸리지 않게 칼끝 쪽으로 밀어 땅에 눕힌다 (검 폭이 땅과 나란하게).
    // 1컷 (가짜 사망)에서 이미 놓았다면 그 자리를 그대로 쓴다 (암전 뒤 검이 옮겨지지 않게)
    private void DropRightSword(Transform hand)
    {
        if (_rightSword == null || _isRightSwordDropped) return;

        _rightSwordLocalPosition = _rightSword.localPosition;
        _rightSwordLocalRotation = _rightSword.localRotation;
        GetDroppedSwordPose(hand, out _droppedSwordPosition, out _droppedSwordRotation);
        _isRightSwordDropped = true;
    }

    // 검을 계속 쥐고 있었다면 향했을 칼끝 방향으로, 손에서 밀어 둔 땅 위 자리와 눕힌 방향.
    // 검 폭은 땅과 나란히 두고, 손잡이 끝 → 칼끝 땅 기울기를 따라 눕혀 검 어디도 떠 있거나 묻히지 않게 한다
    private void GetDroppedSwordPose(Transform hand, out Vector3 position, out Quaternion rotation)
    {
        Quaternion held = (_rightSword.parent != null) ? _rightSword.parent.rotation * _rightSwordLocalRotation : _rightSword.rotation;
        Vector3 blade = Flatten(held * Vector3.forward);

        if (blade.sqrMagnitude <= Mathf.Epsilon)
            blade = (_scrapeOutward.sqrMagnitude > Mathf.Epsilon) ? _scrapeOutward : Flatten(transform.forward);

        FitDroppedSwordToGround(hand.position + blade * _droppedSwordPush, blade, out position, out rotation);
    }

    // pivot 자리에 blade 방향(수평)으로 눕힌 검을, 손잡이 끝 → 칼끝 땅 기울기를 따라 땅에 붙인 자리와 방향
    private void FitDroppedSwordToGround(Vector3 pivot, Vector3 blade, out Vector3 position, out Quaternion rotation)
    {
        // 손잡이 끝과 칼끝이 땅에 닿는 선을 검 축으로 삼는다
        Vector2 first = DroppedSwordSupports[0];
        Vector2 last = DroppedSwordSupports[DroppedSwordSupports.Length - 1];
        float firstY = FindGroundHeight(pivot + blade * first.x) + first.y;
        float lastY = FindGroundHeight(pivot + blade * last.x) + last.y;
        float slope = (lastY - firstY) / (last.x - first.x);

        // 그 사이 땅이 솟아 있으면 검이 묻히지 않을 만큼 축을 올린다
        float lift = 0f;

        foreach (Vector2 support in DroppedSwordSupports)
        {
            float axisY = firstY + slope * (support.x - first.x);
            lift = Mathf.Max(lift, FindGroundHeight(pivot + blade * support.x) + support.y - axisY);
        }

        pivot.y = firstY + slope * -first.x + lift;
        Vector3 axis = (blade + Vector3.up * slope).normalized;
        position = pivot;
        rotation = Quaternion.LookRotation(axis, Vector3.Cross(Vector3.up, blade));
    }

    private void RestoreRightSword()
    {
        if (!_isRightSwordDropped) return;

        _isRightSwordDropped = false;
        _isRightSwordFalling = false;

        if (_rightSword != null)
            _rightSword.SetLocalPositionAndRotation(_rightSwordLocalPosition, _rightSwordLocalRotation);
    }

    // 2컷 : 축 늘어져 있던 손이 갑자기 들렸다가 손가락을 쫙 펼쳐 땅을 내리짚고, 펼친 채 마디마디에 힘을 주며 끊기듯 땅을 긁는다.
    // 그 손을 짚은 채 몸을 일으키려는 (일어나기 동작 앞부분) 순간 암전한다.
    // 손 너머 위에서 몸을 내려다봐, 몸통은 화면 왼쪽 위·머리는 오른쪽 위·손은 왼쪽 아래~가운데에 온다
    private IEnumerator ScrapeShot()
    {
        Transform hand = _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.RightHand) : null;

        if (hand == null || _scrapeOutward.sqrMagnitude <= Mathf.Epsilon)
        {
            yield return new WaitForSeconds(_scrapeShotDuration);
            yield break;
        }

        // 손가락 클립을 밝아지는 순간부터 다시 튼다
        if (_fingerLayer >= 0)
            _animator.Play(PhaseHandScrapeHash, _fingerLayer, 0f);

        var side = Vector3.Cross(Vector3.up, _scrapeOutward);
        GetScrapeCamera(out Vector3 cameraStart, out Vector3 lookAt);
        Vector3 pushDirection = (lookAt - cameraStart).normalized;
        _riseLookTarget = cameraStart;

        GameObject scrapeDust = null;
        bool hasSlammed = false;
        float elapsed = 0f;

        while (elapsed < _scrapeShotDuration)
        {
            elapsed += Time.deltaTime;
            float t = SmoothStep01(elapsed / _scrapeShotDuration);
            float scrape = StutterProgress(Mathf.Clamp01((elapsed - _scrapeStartTime) / _scrapeDuration), _scrapeJerks);

            // 내리짚기 : 앞쪽 절반에 손이 들리고, 뒤쪽 절반에 빠르게 내려온다
            float slam = Mathf.Clamp01((elapsed - _slamTime) / _slamDuration);
            float slamLift = (slam <= 0f || slam >= 1f) ? 0f : Mathf.Sin(slam * Mathf.PI) * _slamLift;

            // 손끝은 땅에 둔 채 손등을 둥글게 들어 올리고 (손끝이 아래로), 이어서 손끝으로 땅을 긁으며 몸 쪽으로 끌어당긴다. 힘이 들어가 떨린다
            float arch = SmoothStep01((elapsed - _archStartTime) / _archDuration);
            bool isStraining = elapsed >= _slamTime + _slamDuration && scrape < 1f;
            var tremble = new Vector3(Mathf.PerlinNoise(elapsed * ScrapeTrembleFrequency, 0f) - 0.5f, 0f, Mathf.PerlinNoise(0f, elapsed * ScrapeTrembleFrequency) - 0.5f);
            _scrapeHandPosition = _scrapePlant - _scrapeArmDirection * (_scrapeDistance * scrape) + Vector3.up * (_archLift * arch + slamLift)
                + tremble * (isStraining ? ScrapeTremble * 2f : 0f);
            float pitch = Mathf.Lerp(_archPitch * arch, _scrapeWristPitch, scrape);
            _scrapeElbowLift = _elbowBendLift * scrape;
            _scrapeHandRotation = Quaternion.AngleAxis(pitch, side) * _scrapePalmDown;

            // 내리짚는 순간 : 흙먼지가 일고 화면이 덜컥 흔들린다
            if (!hasSlammed && slam >= 1f)
            {
                hasSlammed = true;
                SpawnEffect(_plantDustPrefab, GetFingertip(hand), Quaternion.identity, null, _handDustScale);
                _camera.Shake(_slamShakeAmplitude, _slamShakeDuration);
            }

            if (scrapeDust == null && scrape > 0f && scrape < 1f)
                scrapeDust = SpawnEffect(_scrapeDustPrefab, GetFingertip(hand), Quaternion.identity, null, _handDustScale);

            if (scrapeDust != null)
            {
                scrapeDust.transform.position = GetFingertip(hand);

                if (scrape >= 1f)
                {
                    StopEffect(scrapeDust);
                    scrapeDust = null;
                }
            }

            // 짚은 손에 힘을 실어 윗몸을 끊기듯 들어 올리며, 고개를 카메라 쪽으로 든다
            _riseWeight = StutterProgress(Mathf.Clamp01((elapsed - _riseStartTime) / _riseDuration), RiseJerks);

            _camera.Set(cameraStart + pushDirection * (_scrapeCameraPush * t), lookAt, _scrapeFov);

            yield return null;
        }

        if (scrapeDust != null)
            StopEffect(scrapeDust);
    }

    // 몸(엉덩이 → 머리)이 화면 왼쪽 → 오른쪽으로 눕고, 손이 카메라 쪽(화면 아래)에 오도록 몸 너머를 내려다보는 자리
    private void GetScrapeCamera(out Vector3 position, out Vector3 lookAt)
    {
        Transform hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
        Transform head = _animator.GetBoneTransform(HumanBodyBones.Head);
        Vector3 bodyCenter = (hips != null && head != null) ? (hips.position + head.position) * 0.5f : _scrapeShoulder;
        Vector3 screenRight = (hips != null && head != null) ? Flatten(head.position - hips.position) : Vector3.Cross(Vector3.up, _scrapeArmDirection);

        // 몸을 일으킬 때 머리 쪽이 들리도록 돌리는 축 (엉덩이 → 머리 방향 × 위)
        _riseAxis = Vector3.Cross(screenRight, Vector3.up);
        var viewForward = Vector3.Cross(screenRight, Vector3.up);

        // 손이 몸 너머에 있으면 손이 화면 위로 가므로, 손 쪽에서 몸을 보도록 뒤집는다 (머리는 왼쪽으로 간다)
        if (Vector3.Dot(_scrapePlant - bodyCenter, viewForward) > 0f)
            viewForward = -viewForward;

        lookAt = Vector3.Lerp(_scrapePlant, bodyCenter, _scrapeFocusBlend) + screenRight * _scrapeScreenShift;
        position = lookAt - viewForward * _scrapeCameraDistance + Vector3.up * _scrapeCameraHeight;
    }

    // 0→1 로 가되 count 번 끊기듯 (빨라졌다 멈칫하며) 나아간다. 되돌아가지는 않는다
    private static float StutterProgress(float t, int count)
    {
        float frequency = 2f * Mathf.PI * count;
        return Mathf.Clamp01(t - Mathf.Sin(frequency * t) / frequency);
    }

    // 손가락이 outward 를, 손등이 위를 향하는 오른손 뼈 방향. 손 뼈 축은 리그마다 달라 손가락 뼈 자리에서 구한다
    private Quaternion GetPalmDownRotation(Transform hand, Vector3 outward)
    {
        Transform middle = _animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        Transform index = _animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
        Transform little = _animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);

        if (middle == null || index == null || little == null) return hand.rotation;

        var inverse = Quaternion.Inverse(hand.rotation);
        Vector3 fingerLocal = inverse * (middle.position - hand.position);
        Vector3 thumbSideLocal = inverse * (index.position - little.position);

        // 오른손바닥이 아래를 보고 손가락이 앞을 향하면 엄지 쪽은 왼쪽이고, 손등(위)은 엄지 쪽 × 손가락이다
        var backLocal = Vector3.Cross(thumbSideLocal, fingerLocal);

        return Quaternion.LookRotation(outward, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(fingerLocal, backLocal));
    }

    // 오른손 가운뎃손가락 끝 (없으면 손)
    private Vector3 GetFingertip(Transform hand)
    {
        Transform tip = _animator.GetBoneTransform(HumanBodyBones.RightMiddleDistal);

        return (tip != null) ? tip.position : hand.position;
    }

    // 2-1컷 : 손을 거두고 검을 손에 돌려준 뒤, 한 발을 디딘 자세부터 일어난다 (Standing Up).
    // 옆에서 다리를 가까이 잡고, 다 일어서면 (Idle 로 넘어가지 않고) 끊는다. 발이 땅을 뚫지 않게 IK 로 들어 올린다
    private IEnumerator GetUpShot()
    {
        _scrapeWeight = 0f;
        _riseWeight = 0f;
        RestoreRightSword();

        // 일어나기 동작은 손을 펴고 있어, 손에 돌려준 검을 쥔 손가락 자세(4컷 손 클립과 같은 자세)를 덮어쓴다. 연출이 끝나면 끈다 (Finish)
        if (_fingerLayer >= 0)
        {
            _animator.Play(PhaseSwordGripHash, _fingerLayer, 0f);
            _animator.SetLayerWeight(_fingerLayer, 1f);
        }

        // 쓰러진 자리에서 플레이어 쪽을 보고 한 발을 디딘 자세부터 일어난다 (컷이 바뀌는 순간이라 자세가 바뀌어도 보이지 않는다).
        // 바로 자세를 입혀, 카메라가 쓰러진 자세 기준으로 자리를 잡았다가 튀지 않게 한다
        _boss.StandAtFallenBody();
        StandAtBattleStart();
        FaceBossToPlayer();
        _animator.speed = _getUpSpeed;
        _animator.Play(PhaseStandingUpHash, 0, _standUpStartProgress);
        _animator.Update(0f);
        BeginFootGrounding();

        // 첫 화면부터 발이 땅 위에 있도록, 시간을 흘리지 않고 발 높이를 미리 맞춰 둔다
        for (int i = 0; i < FootGroundPresolveCount; i++)
        {
            UpdateFootGrounding();
            _animator.Update(0f);
        }

        Vector3 legs = GetKneeCenter();

        // 늘 보스 왼쪽 다리 쪽 옆에서 찍는다. 벤치·벽 같은 것에 가리면 왼쪽 반 바퀴 안에서만 돌려 가리지 않는 자리를 찾는다
        // (예전에는 플레이어 반대쪽 옆을 골라, 플레이어가 선 쪽에 따라 오른쪽 · 왼쪽 다리가 번갈아 찍혔다)
        Vector3 side = -Vector3.Cross(Vector3.up, Flatten(transform.forward));
        Vector3 cameraStart = FindClearCameraPosition(legs, side, GetUpCameraMaxSearchAngle);
        Vector3 lookAt = legs;
        Vector3 lookVelocity = Vector3.zero;
        float standUntil = -1f;
        float timeout = Time.time + GetUpTimeout;
        float elapsed = 0f;

        while (standUntil < 0f || Time.time < standUntil)
        {
            elapsed += Time.deltaTime;

            // 다 일어서면 일어나기 동작을 아주 천천히 이어 재생하며 잠깐 머문 뒤 끊는다.
            // 그대로 재생하면 클립 뒷부분에서 두 발이 한 번 튀어 올라, 암전이 덮을 때까지 그 앞에 머물게 한다
            if (standUntil < 0f && (IsStateFinished(PhaseStandingUpHash, _standUpEndProgress) || Time.time >= timeout))
            {
                standUntil = Time.time + _getUpHold;
                _animator.speed = _getUpSpeed * StandSettleSpeedRatio;
            }

            lookAt = Vector3.SmoothDamp(lookAt, GetKneeCenter(), ref lookVelocity, _faceLookSmoothTime);
            Vector3 push = (lookAt - cameraStart).normalized * (_getUpCameraPush * SmoothStep01(elapsed / GetUpTimeout));
            _camera.Set(cameraStart + push, lookAt, _getUpFov);

            yield return null;
        }

        // 발 IK 를 끄면 발이 한 번에 1~2cm 움직이므로, 화면이 다 어두워진 다음 컷 준비 때 끈다 (PrepareFaceOffscreen)
    }

    // 두 무릎 가운데 (못 찾으면 보스 발치 위)
    private Vector3 GetKneeCenter()
    {
        Transform left = _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg) : null;
        Transform right = _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.RightLowerLeg) : null;

        if (left == null || right == null) return transform.position + Vector3.up * FallbackKneeHeight;

        return (left.position + right.position) * 0.5f;
    }

    // target 을 preferred 방향 옆에서 보는 자리부터 시작해 몸 둘레로 돌려 가며, 사이에 막는 것이 없는 첫 자리 (모두 막히면 처음 자리).
    // 콜라이더가 없는 소품(벤치 등)도 있어 메시 범위까지 본다 (컷이 시작할 때 한 번만 찾는다)
    // preferred 쪽에서 시작해 maxAngle (도) 안에서만 돌려 본다
    private Vector3 FindClearCameraPosition(Vector3 target, Vector3 preferred, float maxAngle)
    {
        MeshRenderer[] sceneRenderers = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
        Vector3 first = Vector3.zero;

        for (int i = 0; i < CameraSearchAngles.Length; i++)
        {
            if (Mathf.Abs(CameraSearchAngles[i]) > maxAngle) continue;

            Vector3 direction = Quaternion.AngleAxis(CameraSearchAngles[i], Vector3.up) * preferred;
            Vector3 position = transform.position + direction * _getUpCameraDistance + Vector3.up * _getUpCameraHeight;

            if (i == 0)
                first = position;

            if (!IsViewBlocked(position, target, sceneRenderers)) return position;
        }

        return first;
    }

    private bool IsViewBlocked(Vector3 from, Vector3 to, MeshRenderer[] sceneRenderers)
    {
        if (Physics.Linecast(from, to, CameraBlockMask, QueryTriggerInteraction.Ignore)) return true;

        var ray = new Ray(from, to - from);
        float length = Vector3.Distance(from, to);

        foreach (MeshRenderer sceneRenderer in sceneRenderers)
        {
            if (sceneRenderer == null || !sceneRenderer.enabled || !sceneRenderer.gameObject.activeInHierarchy) continue;
            if (sceneRenderer.transform.IsChildOf(transform) || (_player != null && sceneRenderer.transform.IsChildOf(_player))) continue;

            // 건물·바닥처럼 아주 큰 메시는 범위 상자가 시야를 다 덮어 버려 빼고 본다
            Bounds bounds = sceneRenderer.bounds;

            if (bounds.size.sqrMagnitude > MaxBlockerSize * MaxBlockerSize) continue;

            if (bounds.IntersectRay(ray, out float distance) && distance < length) return true;
        }

        return false;
    }

    // 애니메이터가 stateHash 상태에 들어가 progress 만큼 재생했는지 (Play 직후에는 아직 들어가지 않았을 수 있다)
    private bool IsStateFinished(int stateHash, float progress)
    {
        AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);

        return state.shortNameHash == stateHash && state.normalizedTime >= progress;
    }

    // 2-2컷 : 보스가 바라보는 플레이어의 검을 클로즈업한다. 보스 쪽에서 검날의 납작한 면을 보며 손잡이 → 칼끝으로 훑고, 빛이 검날을 따라 미끄러진다.
    // (보스는 화면 밖이라, 이 사이에 플레이어를 보고 서서 검을 내려 든 자세로 바꿔 둔다)
    private IEnumerator PlayerSwordShot()
    {
        PrepareFaceOffscreen();

        MeshRenderer sword = FindPlayerSword();

        if (sword == null) yield break;

        Transform swordTransform = sword.transform;
        Light glint = CreateGlow("PlayerSwordGlint", swordTransform, _playerSwordGlintRange);
        glint.color = _playerSwordGlintColor;

        // 컷을 시작할 때의 검 자리 · 검날 방향을 기억해 두고 그 검날을 따라 훑는다.
        // 플레이어 애니메이션으로 검이 흔들려도 카메라가 따라 흔들리지 않게 한다 (검날은 메시 Y 축)
        Vector3 center = sword.bounds.center;
        Vector3 blade = swordTransform.up;
        float length = sword.localBounds.size.y * swordTransform.lossyScale.y;

        // 늘 플레이어 뒤쪽 (보스 반대쪽)에서 검을 보고, 그 너머로 보스 쪽을 바라본다.
        // 검의 납작한 면 · 몸 쪽 방향으로 정하면, 연출을 시작할 때 플레이어 자세(카메라 · 고정 대상 · 들고 있던 동작)에 따라 카메라가 엉뚱한 쪽으로 간다
        Vector3 face = Flatten(center - GetHeadPosition());

        if (face.sqrMagnitude <= Mathf.Epsilon)
            face = Flatten(-_player.forward);

        float elapsed = 0f;

        while (elapsed < _playerSwordShotDuration && sword != null)
        {
            elapsed += Time.deltaTime;
            float t = SmoothStep01(elapsed / _playerSwordShotDuration);

            Vector3 lookAt = center + blade * (length * Mathf.Lerp(_playerSwordSweep.x, _playerSwordSweep.y, t));
            _camera.Set(lookAt + face * _playerSwordCameraDistance + Vector3.up * PlayerSwordCameraLift, lookAt, _playerSwordFov);

            // 반짝임 : 시선보다 조금 앞서 검날을 따라 지나가며 밝아졌다 사라진다
            glint.transform.position = center + blade * (length * Mathf.Lerp(_playerSwordSweep.x, _playerSwordSweep.y + PlayerSwordGlintLead, t)) + face * PlayerSwordGlintOffset;
            glint.intensity = _playerSwordGlintIntensity * Mathf.Sin(t * Mathf.PI);

            yield return null;
        }

        if (glint != null)
            Destroy(glint.gameObject);
    }

    // 플레이어가 지금 들고 있는 검 (오른손 먼저). 플레이어 프리팹의 검 이름으로 찾는다
    private MeshRenderer FindPlayerSword()
    {
        if (_player == null) return null;

        Animator playerAnimator = _player.GetComponentInChildren<Animator>();
        Transform rightHand = (playerAnimator != null && playerAnimator.isHuman) ? playerAnimator.GetBoneTransform(HumanBodyBones.RightHand) : null;
        Transform searchRoot = (rightHand != null) ? rightHand : _player;

        foreach (MeshRenderer meshRenderer in searchRoot.GetComponentsInChildren<MeshRenderer>(false))
        {
            if (meshRenderer.transform.parent != null && meshRenderer.transform.parent.name == PlayerSwordName)
                return meshRenderer;
        }

        return null;
    }

    // 3컷 준비 (2-2컷 동안, 보스는 화면 밖) : 선 자리에서 플레이어를 보게 하고, 들고 있던 검이 얼굴 앞을 가로지르지 않게 미리 내려 든다.
    // 2-1컷에서 켜 둔 발 IK 도 여기서 끈다
    private void PrepareFaceOffscreen()
    {
        _isGroundingFeet = false;
        _animator.speed = 1f;
        _boss.StandAtFallenBody();
        StandAtBattleStart();
        FaceBossToPlayer();
        _animator.CrossFadeInFixedTime(IdleHash, 0f);
        _swordHoldWeight = 1f;
    }

    // 3컷 : 선 채로 플레이어를 보며 고개를 살짝 갸웃했다가 돌아오며, 붉은 빛이 번쩍이는 순간 얼굴 VFX 가 켜진다. 얼굴로 천천히 다가간다
    private IEnumerator FaceShot()
    {
        _animator.CrossFadeInFixedTime(PhaseHeadTiltHash, CrossFadeDuration);

        Vector3 forward = Flatten(transform.forward);
        Vector3 lookAt = GetHeadPosition();
        Vector3 lookVelocity = Vector3.zero;
        bool hasFaceEffect = false;
        float elapsed = 0f;

        while (elapsed < _faceShotDuration)
        {
            elapsed += Time.deltaTime;
            float t = SmoothStep01(elapsed / _faceShotDuration);

            lookAt = Vector3.SmoothDamp(lookAt, GetHeadPosition(), ref lookVelocity, _faceLookSmoothTime);
            float distance = Mathf.Lerp(_faceStartDistance, _faceEndDistance, t);
            Vector3 position = lookAt + forward * distance + Vector3.up * _faceHeightOffset;
            _fovKick = Mathf.MoveTowards(_fovKick, 0f, _faceIgniteFovKick / _faceSwellDuration * Time.deltaTime);
            _camera.Set(position, lookAt, Mathf.Lerp(_faceStartFov, _faceEndFov, t) - _fovKick);

            if (!hasFaceEffect && elapsed >= _faceEffectTime)
            {
                hasFaceEffect = true;
                StartCoroutine(IgniteFaceEffect());
            }

            yield return null;
        }

        if (!hasFaceEffect)
            _boss.ShowFaceEffect();
    }

    // 얼굴 VFX : (예고 깜빡임이 있으면 그 뒤) 붉은 빛이 번쩍이는 바로 그 순간 켜져 우웅- 크게 부풀어 오르며 화면을 누르고 가라앉는다.
    // (파티클은 계속 돌고 그리기만 껐다 켠다)
    private IEnumerator IgniteFaceEffect()
    {
        GameObject face = _boss.FaceEffect;

        if (face == null) yield break;

        ParticleSystemRenderer[] renderers = face.GetComponentsInChildren<ParticleSystemRenderer>(true);
        SetRenderersEnabled(renderers, false);
        _boss.ShowFaceEffect();
        CreateFaceGlow();

        Transform faceTransform = face.transform;
        Vector3 baseScale = faceTransform.localScale;
        bool isOn = true;

        foreach (float duration in _faceFlickerTimes)
        {
            SetRenderersEnabled(renderers, isOn);
            SetFaceGlow(isOn ? _faceGlowIntensity * 0.5f : 0f);
            yield return new WaitForSeconds(duration);
            isOn = !isOn;
        }

        SetRenderersEnabled(renderers, true);

        if (_faceIgniteCue != null)
            PlayCinematicSound(_faceIgniteCue);

        if (_camera != null)
            _camera.Shake(_faceIgniteShakeAmplitude, _faceSwellDuration);

        _fovKick = _faceIgniteFovKick;
        float elapsed = 0f;

        while (elapsed < _faceSwellDuration)
        {
            elapsed += Time.deltaTime;

            // 켜지는 순간 빛이 가장 밝게 번쩍이고, VFX 는 최대로 부풀었다가 (빠르게) 1 로 가라앉으며 (천천히) 빛도 조금 가라앉는다
            float rise = Mathf.Clamp01(elapsed / _faceSwellRiseDuration);
            float settle = Mathf.Clamp01((elapsed - _faceSwellRiseDuration) / (_faceSwellDuration - _faceSwellRiseDuration));
            float scale = (elapsed < _faceSwellRiseDuration)
                ? Mathf.Lerp(_faceIgniteStartScale, _faceSwellScale, 1f - (1f - rise) * (1f - rise))
                : Mathf.Lerp(_faceSwellScale, 1f, SmoothStep01(settle));

            faceTransform.localScale = baseScale * scale;
            SetFaceGlow(_faceGlowIntensity * (elapsed < _faceSwellRiseDuration ? 1f : Mathf.Lerp(1f, _faceGlowSustainRatio, SmoothStep01(settle))));
            yield return null;
        }

        faceTransform.localScale = baseScale;
        SetFaceGlow(_faceGlowIntensity * _faceGlowSustainRatio);
    }

    private static void SetRenderersEnabled(ParticleSystemRenderer[] renderers, bool isEnabled)
    {
        foreach (ParticleSystemRenderer particleRenderer in renderers)
        {
            if (particleRenderer != null)
                particleRenderer.enabled = isEnabled;
        }
    }

    // 얼굴 앞에 붉은 점광을 띄운다 (머리를 따라간다)
    private void CreateFaceGlow()
    {
        EndFaceGlow();

        Transform head = _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.Head) : null;
        _faceGlow = CreateGlow("BossFaceGlow", head != null ? head : transform, _faceGlowRange);
        _faceGlow.transform.position = GetHeadPosition() + Flatten(transform.forward) * FaceGlowForward;
    }

    private void SetFaceGlow(float intensity)
    {
        if (_faceGlow != null)
            _faceGlow.intensity = intensity;
    }

    private void EndFaceGlow()
    {
        if (_faceGlow != null)
            Destroy(_faceGlow.gameObject);

        _faceGlow = null;
    }

    // parent 에 붙는 붉은 점광 (처음 세기 0)
    private Light CreateGlow(string glowName, Transform parent, float range)
    {
        var glowObject = new GameObject(glowName);
        glowObject.transform.SetParent(parent, false);
        _spawnedEffects.Add(glowObject);

        Light glow = glowObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = _faceGlowColor;
        glow.range = range;
        glow.intensity = 0f;
        glow.shadows = LightShadows.None;
        return glow;
    }

    // 4컷 준비 (암전 동안) : 두 손을 가슴 앞에 들어 둔다 (컷이 시작할 때 손이 올라오며 카메라가 따라 도는 일이 없게)
    private void PrepareHandLookInBlack()
    {
        _animator.CrossFadeInFixedTime(PhaseHandLookHash, 0f);
        _handPoseWeight = 1f;
        _swordShowBlend = 1f;
        _swordHoldWeight = 1f;
    }

    // 4컷 : 보스 시점으로 얼굴 앞 위에서, 가슴 앞에 든 두 손을 내려다본다 (처음부터 손 구도, 카메라는 돌지 않는다).
    // 원본 검을 쥔 오른손 옆에 편 왼손바닥에 힘이 모였다 터지며 검이 타오르듯 생겨난다
    private IEnumerator HandLookShot()
    {
        // 손가락 클립(펴 있다가 검이 생길 때 쥠)을 밝아지는 순간부터 다시 튼다
        _animator.Play(PhaseHandLookHash, 0, 0f);

        Quaternion basis = GetBodyBasis();
        Transform chest = _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.Chest) : null;
        Vector3 chestPosition = (chest != null) ? chest.position : transform.position + Vector3.up * BodyLookHeight;

        // 두 손 IK 목표의 가운데를 화면 가운데에 두고, 머리 자리에 고정한 카메라로 본다
        Vector3 lookAt = chestPosition + basis * ((_handHoldOffset + _swordHandShowOffset) * 0.5f + _povLookOffset);
        Vector3 cameraStart = GetHeadPosition() + basis * _povCameraOffset;
        Vector3 pushDirection = (lookAt - cameraStart).normalized;
        bool hasDuplicated = false;
        float elapsed = 0f;

        while (elapsed < _handLookShotDuration)
        {
            elapsed += Time.deltaTime;

            Vector3 push = pushDirection * (_povPush * SmoothStep01(elapsed / _handLookShotDuration));
            _fovKick = Mathf.MoveTowards(_fovKick, 0f, _releaseFovKick / _releaseFovKickDuration * Time.deltaTime);
            _camera.Set(cameraStart + push, lookAt, _povFov - _fovKick);

            if (!hasDuplicated && elapsed >= _chargeStartTime)
            {
                hasDuplicated = true;
                StartCoroutine(DuplicateSword());
            }

            yield return null;
        }

        if (!hasDuplicated)
            _boss.ShowLeftHandSword();
    }

    // 플레이어의 무기 전환처럼 : 원본 검에 기운이 오르고, 왼손바닥으로 붉은 기운이 빨려 들며 빛과 떨림이 점점 커진다.
    // 그동안 검이 가장자리부터 타오르듯 (디졸브) 생겨나, 터지는 순간 다 생겨난 검을 주먹으로 쥐고 검 기운이 피어오른다
    private IEnumerator DuplicateSword()
    {
        GameObject leftSword = _boss.LeftHandSword;

        if (leftSword == null)
        {
            _boss.ShowLeftHandSword();
            yield break;
        }

        Transform sword = leftSword.transform;
        Transform socket = (sword.parent != null) ? sword.parent : sword;
        Transform palm = CreatePalmAnchor(socket, sword);
        BeginLeftSwordGrip(sword);

        GameObject charge = SpawnEffect(_chargeEffectPrefab, palm.position, socket.rotation, palm, 1f);
        GameObject sourceAura = SpawnBladeEffect(_bladeAuraPrefab, _rightSword);
        Light palmGlow = CreateGlow("BossPalmGlow", palm, _chargeGlowRange);
        float nextTransfer = 0f;
        float elapsed = 0f;

        // 터지는 순간 (힘이 다 모인 때) 검이 다 생겨나도록 그만큼 앞서 생겨나기 시작한다
        float appearStart = Mathf.Max(0f, _chargeDuration - _swordAppearDuration);
        float appearLength = Mathf.Max(_chargeDuration - appearStart, Mathf.Epsilon);
        bool isAppearing = false;

        while (elapsed < _chargeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / _chargeDuration);

            if (!isAppearing && elapsed >= appearStart)
            {
                isAppearing = true;
                BeginLeftSwordAppear(leftSword);
            }

            if (_leftSwordDissolver != null)
                _leftSwordDissolver.SetVisibility(SmoothStep01((elapsed - appearStart) / appearLength));

            // 모일수록 빛이 일렁이며 밝아지고 떨림이 커지며, 원본 검에서 붉은 기운 줄기가 연달아 왼손바닥으로 날아든다
            float flicker = 1f - ChargeGlowFlickerAmount * Mathf.PerlinNoise(elapsed * ChargeGlowFlickerSpeed, 0f);
            palmGlow.intensity = _chargeGlowIntensity * t * t * flicker;
            _camera.Shake(_chargeShakeAmplitude * t * t, ChargeShakeRefresh);

            if (elapsed >= nextTransfer && elapsed < _chargeDuration - _transferDuration)
            {
                nextTransfer = elapsed + _transferInterval;
                StartCoroutine(FlyTransferWisp(palm));
            }

            yield return null;
        }

        // 힘이 모이는 동안 생겨나지 못했으면 (모이는 시간이 0) 여기서 바로 생겨나게 한다
        if (!isAppearing)
            BeginLeftSwordAppear(leftSword);

        // 터짐 : 검이 다 생겨난 순간, 손바닥에서 섬광·폭발이 터지고 검날 전체에서 불티·검은 연기가 터진다 (주먹은 이때 검을 쥔다)
        RestoreLeftSword();
        PlayCinematicSound(_swordForgedCue);
        StopEffect(charge);
        StopEffect(sourceAura);
        SpawnEffect(_releaseEffectPrefab, palm.position, Quaternion.identity, null, 1f);
        SpawnEffect(_releaseBurstPrefab, palm.position, GetBodyBasis(), null, _releaseBurstScale);
        SpawnEffect(_releaseEffectPrefab, sword.position + sword.forward * BladeAuraCenter, Quaternion.identity, null, _forgeCompleteFlashScale);
        StartCoroutine(SlowMotion());
        _camera.Shake(_releaseShakeAmplitude, _releaseShakeDuration);
        _fovKick = _releaseFovKick;
        StartCoroutine(FadeOutGlow(palmGlow, _chargeGlowIntensity * ChargeGlowFlashMultiplier, ChargeGlowFadeDuration));

        SpawnBladeEffect(_forgeEffectPrefab, sword);
        GameObject aura = SpawnBladeEffect(_bladeAuraPrefab, sword);

        if (_bladeAuraDuration > 0f)
            yield return new WaitForSeconds(_bladeAuraDuration);

        StopEffect(aura);
    }

    // 왼손바닥 가운데에서 생겨날 검(정수로 쥔 손잡이 축) 쪽으로 당긴 자리에, 손을 따라 움직이는 빈 오브젝트를 붙인다.
    // 검을 아직 고쳐 쥐기 전(역수로 쥔 처음 자세)에 부른다. 손 뼈를 찾지 못하면 fallback 을 쓴다
    private Transform CreatePalmAnchor(Transform fallback, Transform sword)
    {
        if (!_animator.isHuman) return fallback;

        Transform hand = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
        Transform middle = _animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
        Transform index = _animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
        Transform little = _animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal);

        if (hand == null || middle == null || index == null || little == null) return fallback;

        Vector3 finger = middle.position - hand.position;
        Vector3 center = hand.position + finger * PalmCenterRatio;

        // 왼손은 손가락 × 엄지 쪽이 손등 쪽이다 (오른손은 반대, GetPalmDownRotation). 손바닥 쪽으로 조금 띄운다
        var back = Vector3.Cross(finger, index.position - little.position);

        if (back.sqrMagnitude > Mathf.Epsilon)
            center -= back.normalized * PalmSurfaceOffset;

        // 주먹 안 손잡이 가운데를 지나는, 정수로 쥔 검 축 위에서 가장 가까운 점 쪽으로 당긴다 (PoseLeftSwordGrip 과 같은 축)
        Vector3 fist = sword.position + sword.rotation * (Vector3.forward * (SwordGripCenter * sword.lossyScale.z));
        Vector3 axis = TryGetLeftForwardGrip(out Quaternion forwardGrip) ? forwardGrip * Vector3.forward : sword.forward;
        Vector3 onSword = fist + axis * Vector3.Dot(center - fist, axis);
        center = Vector3.Lerp(center, onSword, PalmToSwordBlend);

        var anchor = new GameObject("BossPalmAnchor");
        anchor.transform.SetParent(hand, false);
        anchor.transform.position = center;
        _spawnedEffects.Add(anchor);

        return anchor.transform;
    }

    // 왼손 검을 켜고 (안 보이는 상태에서) 디졸브로 생겨나기 시작한다
    private void BeginLeftSwordAppear(GameObject leftSword)
    {
        _boss.ShowLeftHandSword(false);

        if (_swordDissolveMaterial == null) return;

        _leftSwordDissolver = new BossSwordDissolver(leftSword, _swordDissolveMaterial);
        _leftSwordDissolver.SetVisibility(0f);
    }

    // 검날을 따라 VFX 를 띄운다 (VFX 상자 축(Y)을 검 축(Z)에 맞춰 검날 가운데에 붙인다)
    private GameObject SpawnBladeEffect(GameObject prefab, Transform sword)
    {
        if (sword == null) return null;

        GameObject effect = SpawnEffect(prefab, sword.position, sword.rotation, sword, 1f);

        if (effect != null)
            effect.transform.SetLocalPositionAndRotation(Vector3.forward * BladeAuraCenter, BladeAuraRotation);

        return effect;
    }

    // 원본 검날의 한 점에서 target(왼손바닥)으로 휘어 날아드는 붉은 기운 한 줄기 (빛 꼬리). 끝으로 갈수록 빨라진다
    private IEnumerator FlyTransferWisp(Transform target)
    {
        if (_rightSword == null || _transferTrailMaterial == null || target == null) yield break;

        var wisp = new GameObject("BossTransferWisp");
        _spawnedEffects.Add(wisp);

        Vector3 start = _rightSword.position + _rightSword.forward * Random.Range(TransferBladeStart, TransferBladeEnd);
        wisp.transform.position = start;

        TrailRenderer trail = wisp.AddComponent<TrailRenderer>();
        trail.sharedMaterial = _transferTrailMaterial;
        trail.time = _transferTrailTime;
        trail.widthMultiplier = _transferWidth;
        trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        trail.startColor = _transferColor;
        trail.endColor = new Color(_transferColor.r, _transferColor.g, _transferColor.b, 0f);
        trail.minVertexDistance = TransferMinVertexDistance;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;

        Vector3 bend = (Vector3.up + Random.insideUnitSphere) * TransferArcHeight;
        float elapsed = 0f;

        while (elapsed < _transferDuration && target != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / _transferDuration);
            Vector3 end = target.position;
            wisp.transform.position = QuadraticBezier(start, (start + end) * 0.5f + bend, end, t * t);
            yield return null;
        }

        Destroy(wisp, _transferTrailTime);
    }

    // 힘이 터지는 순간 잠깐 느리게 했다가 원래 빠르기로 되돌린다 (실제 시간 기준). 끊기면 Finish 가 되돌린다
    private IEnumerator SlowMotion()
    {
        if (!_isSlowMotion)
            _timeScaleBeforeSlow = Time.timeScale;

        _isSlowMotion = true;
        Time.timeScale = _timeScaleBeforeSlow * _releaseSlowScale;
        yield return new WaitForSecondsRealtime(_releaseSlowHold);

        float elapsed = 0f;

        while (elapsed < _releaseSlowRecover)
        {
            elapsed += Time.unscaledDeltaTime;
            Time.timeScale = _timeScaleBeforeSlow * Mathf.Lerp(_releaseSlowScale, 1f, SmoothStep01(elapsed / _releaseSlowRecover));
            yield return null;
        }

        EndSlowMotion();
    }

    private void EndSlowMotion()
    {
        if (!_isSlowMotion) return;

        _isSlowMotion = false;
        Time.timeScale = _timeScaleBeforeSlow;
    }

    // 빛을 from 세기로 번쩍인 뒤 duration 초 동안 꺼뜨리고 지운다
    private static IEnumerator FadeOutGlow(Light glow, float from, float duration)
    {
        float elapsed = 0f;

        while (elapsed < duration && glow != null)
        {
            elapsed += Time.deltaTime;
            glow.intensity = from * (1f - SmoothStep01(elapsed / duration));
            yield return null;
        }

        if (glow != null)
            Destroy(glow.gameObject);
    }

    private void RestoreLeftSword()
    {
        if (_leftSwordDissolver == null) return;

        _leftSwordDissolver.Restore();
        _leftSwordDissolver = null;
    }

    // VFX 를 띄운다 (연출 VFX 프리팹은 저절로 재생되지 않아 직접 켠다). scale 은 프리팹 크기에 곱한다
    private GameObject SpawnEffect(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent, float scale)
    {
        if (prefab == null) return null;

        GameObject effect = Instantiate(prefab, position, rotation, parent);
        effect.transform.localScale = prefab.transform.localScale * scale;

        ParticleSystem root = effect.GetComponentInChildren<ParticleSystem>();
        _spawnedEffects.Add(effect);

        if (root == null) return effect;

        root.Play(true);

        // 한 번 터지는 VFX 는 끝나면 지운다
        if (!root.main.loop)
            Destroy(effect, root.main.duration + EffectCleanupDelay);

        return effect;
    }

    // 반복 VFX 를 새로 뿜지 않게 멈추고, 남은 입자가 사라진 뒤 지운다
    private static void StopEffect(GameObject effect)
    {
        if (effect == null) return;

        foreach (ParticleSystem particle in effect.GetComponentsInChildren<ParticleSystem>(true))
        {
            particle.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        effect.transform.SetParent(null, true);
        Destroy(effect, EffectCleanupDelay);
    }

    // 5컷 : 전투 준비 자세(각성)를 취하는 보스를 먼저 정면에서 잡고 (천천히 다가간다), 그 자리에서 물러나며 플레이어 숄더뷰로 돌아간다.
    // 플레이어 카메라가 보스를 보도록 잠깐 보스를 고정했다가 푼다
    private IEnumerator ReturnShot()
    {
        // 3컷부터 켜 둔 얼굴의 붉은 빛은 전투 준비 자세에서는 끈다 (얼굴 VFX 는 그대로)
        EndFaceGlow();

        // 체력이 0 인 보스는 고정할 수 없어, 2페이즈 체력을 먼저 채운 뒤 고정한다
        // 전투 준비 자세 소리는 연출 효과음(_returnShotSounds)이 내므로 각성 소리는 끈다
        _boss.BeginPhase2PowerUp(false);
        _boss.StartPhase2Health();
        BeginCameraLockOn();

        Vector3 bossLook = transform.position + Vector3.up * _returnFrontLookHeight;
        Vector3 forward = Flatten(transform.forward);

        // 정면 카메라가 플레이어 뒤로 가 플레이어에게 가리지 않게, 플레이어까지 거리보다 가깝게 둔다
        float frontDistance = _returnFrontDistance;

        if (_player != null)
            frontDistance = Mathf.Min(frontDistance, Vector3.ProjectOnPlane(_player.position - transform.position, Vector3.up).magnitude * ReturnFrontPlayerRatio);

        Vector3 frontPosition = transform.position + forward * frontDistance + Vector3.up * _returnFrontHeight;
        Vector3 frontPush = (bossLook - frontPosition).normalized * _returnFrontPush;

        // 가장 다가간 자리에서도 보스 전신이 세로로 다 들어오는 화각
        float closestDistance = Mathf.Max(Vector3.Distance(frontPosition + frontPush, bossLook), Mathf.Epsilon);
        float frameFov = 2f * Mathf.Atan(_returnFrontFrameHeight * 0.5f / closestDistance) * Mathf.Rad2Deg;
        float frontFov = Mathf.Clamp(Mathf.Max(_returnFrontFov, frameFov), _returnFrontFov, MaxReturnFrontFov);

        float handPoseStart = _handPoseWeight;
        float swordHoldStart = _swordHoldWeight;
        float elapsed = 0f;

        // 정면 : 두 손을 내리며 힘을 터뜨리는 보스를 정면에서 본다
        while (elapsed < _returnFrontHold)
        {
            elapsed += Time.deltaTime;
            LowerHands(elapsed, handPoseStart, swordHoldStart);

            float t = SmoothStep01(elapsed / _returnFrontHold);
            _camera.Set(frontPosition + frontPush * t, bossLook, frontFov);
            yield return null;
        }

        Vector3 startPosition = _camera.Position;
        Quaternion startRotation = _camera.Rotation;
        float startFov = _camera.FieldOfView;
        Vector3 pullDirection = (startPosition - bossLook).normalized + Vector3.up;
        Vector3 control = startPosition + pullDirection.normalized * _returnPullBack;
        float travel = 0f;

        while (travel < _returnShotDuration)
        {
            travel += Time.deltaTime;
            elapsed += Time.deltaTime;
            LowerHands(elapsed, handPoseStart, swordHoldStart);

            float progress = Mathf.Clamp01(travel / _returnShotDuration);
            float t = SmoothStep01(progress);

            Camera main = _camera.MainCamera;
            Vector3 targetPosition = (main != null) ? main.transform.position : startPosition;
            Quaternion targetRotation = (main != null) ? main.transform.rotation : startRotation;
            float targetFov = (main != null) ? main.fieldOfView : startFov;

            Vector3 position = QuadraticBezier(startPosition, control, targetPosition, t);
            var lookAtBoss = Quaternion.LookRotation(bossLook - position);
            var rotation = Quaternion.Slerp(Quaternion.Slerp(startRotation, lookAtBoss, Mathf.Clamp01(t * 3f)), targetRotation, t * t);
            _camera.SetRotation(position, rotation, Mathf.Lerp(startFov, targetFov, t));

            float letterboxOut = Mathf.Clamp01((progress - _letterboxOutStart) / (1f - _letterboxOutStart));
            _screen.SetLetterbox(_letterboxHeight * (1f - SmoothStep01(letterboxOut)));

            // 레터박스가 걷히기 시작하면 HUD(다시 찬 보스 체력바 포함)를 되돌린다
            if (letterboxOut > 0f)
                _screen.RestoreHud();

            if (progress >= _lockOnReleaseProgress)
                EndCameraLockOn();

            yield return null;
        }
    }

    // 전투 준비 자세로 넘어가며 4컷에서 들었던 두 손을 내린다
    private void LowerHands(float elapsed, float handPoseStart, float swordHoldStart)
    {
        float lower = 1f - SmoothStep01(elapsed / _handLowerDuration);
        _handPoseWeight = handPoseStart * lower;
        _swordHoldWeight = swordHoldStart * lower;
    }

    // 연출을 끝낸다 : 화면·카메라·플레이어·검을 원래대로 돌린다
    private void Finish()
    {
        IsPlaying = false;
        _isHoldingPlayerFacing = false;
        _handPoseWeight = 0f;
        _scrapeWeight = 0f;
        _riseWeight = 0f;
        _isGroundingFeet = false;
        _swordHoldWeight = 0f;
        _swordShowBlend = 0f;
        _fovKick = 0f;
        EndSlowMotion();
        RestoreLeftSwordGrip();
        _animator.speed = 1f;
        RestoreRightSword();

        if (_fingerLayer >= 0)
            _animator.SetLayerWeight(_fingerLayer, 0f);

        EndCameraLockOn();
        RestoreLeftSword();
        EndFaceGlow();

        // 끊긴 경우 깜빡이던 얼굴 VFX 가 꺼진 채 남지 않게 다시 그린다
        if (_boss.FaceEffect != null)
            SetRenderersEnabled(_boss.FaceEffect.GetComponentsInChildren<ParticleSystemRenderer>(true), true);

        foreach (GameObject effect in _spawnedEffects)
        {
            if (effect != null)
                Destroy(effect);
        }

        _spawnedEffects.Clear();

        if (_playerActions != null)
        {
            _playerActions.Enable();
            _playerActions = null;
        }

        if (_camera != null)
        {
            _camera.Destroy();
            _camera = null;
        }

        if (_screen != null)
        {
            _screen.Destroy();
            _screen = null;
        }

        CompleteRequest();
    }

    // 플레이어 조작을 막고, 보스를 바라보게 세워 둔다
    private void LockPlayer()
    {
        PlayerController player = FindFirstObjectByType<PlayerController>();

        if (player == null) return;

        _player = player.transform;
        _playerTargeting = player.GetComponent<PlayerTargeting>();
        _playerActions = InputSystem.actions != null ? InputSystem.actions.FindActionMap(PlayerActionMapName) : null;

        if (_playerActions != null)
            _playerActions.Disable();

        Vector3 toBoss = Flatten(transform.position - _player.position);

        if (toBoss.sqrMagnitude > Mathf.Epsilon)
        {
            _playerFacing = Quaternion.LookRotation(toBoss);
            _isHoldingPlayerFacing = true;

            // 플레이어는 서 있을 때 몸과 플레이어 카메라 방향이 크게 벌어지면 제자리 돌기 동작을 한다 (PlayerTurn).
            // 몸만 보스 쪽으로 붙잡아 두면 카메라가 다른 쪽을 볼 때 연출 내내 제자리에서 발을 구르므로, 카메라도 보스 쪽으로 돌린다
            if (player.TryGetComponent(out PlayerCamera playerCamera))
                playerCamera.LookTowards(toBoss);
        }
    }

    // 전투가 시작될 때 메인 카메라가 보스 쪽을 보도록, 플레이어가 보스를 잠깐 고정하게 한다. 이미 고정 중이면 건드리지 않는다
    private void BeginCameraLockOn()
    {
        if (_playerTargeting == null || _player == null || _playerTargeting.IsLockedOn) return;

        _playerTargeting.ToggleLockOn(Flatten(transform.position - _player.position));
        _isTemporaryLockOn = _playerTargeting.IsLockedOn;
    }

    private void EndCameraLockOn()
    {
        if (!_isTemporaryLockOn) return;

        _isTemporaryLockOn = false;

        if (_playerTargeting != null)
            _playerTargeting.ReleaseLockOn();
    }

    private void FaceBossToPlayer()
    {
        if (_player == null) return;

        Vector3 toPlayer = Flatten(_player.position - transform.position);

        if (toPlayer.sqrMagnitude > Mathf.Epsilon)
            transform.rotation = Quaternion.LookRotation(toPlayer);
    }

    // 보스 기준 방향 (x = 오른쪽, y = 위, z = 앞)
    private Quaternion GetBodyBasis()
    {
        return Quaternion.LookRotation(Flatten(transform.forward));
    }

    // point 아래 땅 높이 (못 찾으면 보스 발 높이)
    private float FindGroundHeight(Vector3 point)
    {
        var ray = new Ray(point + Vector3.up * GroundProbeHeight, Vector3.down);

        if (Physics.Raycast(ray, out RaycastHit hit, GroundProbeDistance, 1 << Layers.Ground, QueryTriggerInteraction.Ignore))
            return hit.point.y;

        return transform.position.y;
    }

    private Vector3 GetHeadPosition()
    {
        Transform head = _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.Head) : null;

        return (head != null) ? head.position : transform.position + Vector3.up * FallbackHeadHeight;
    }

    // 화면 전체 검은색을 from → to 로 duration 초 동안 바꾼다
    private IEnumerator Fade(float from, float to, float duration)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            if (_screen != null)
                _screen.SetFade(Mathf.Lerp(from, to, SmoothStep01(elapsed / duration)));

            yield return null;
        }

        if (_screen != null)
            _screen.SetFade(to);
    }

    private static Vector3 QuadraticBezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }

    private static Vector3 Flatten(Vector3 direction)
    {
        direction.y = 0f;
        return direction.normalized;
    }

    private static float SmoothStep01(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }
}
