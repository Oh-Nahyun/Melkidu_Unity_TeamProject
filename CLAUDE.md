# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 프로젝트 개요

- **멜키두 (Melkidu)**: 싱글 플레이 3D 액션·핵앤슬래시. 3인칭 숄더뷰, PC(키보드·마우스).
- 핵심 전투: 한손검으로 패링 누적 → 쌍검 전환 → 패링으로 적을 그로기 상태로 만든다.
- 엔진: **Unity 6000.3.22f1** + URP 17.3, Input System 1.20 (`Assets/InputSystem_Actions.inputactions`).
- C#입니다. 한국어로 답합니다.
- 5인 팀. 역할마다 영역이 나뉜다: 플레이어 / 일반몹·통합 / 엘리트 / 보스 / UI·환경.
- 빌드 씬은 `Assets/01.Scenes/Main/MainScene.unity` 하나뿐이다.
- `.asmdef`가 없으므로 모든 게임 코드는 `Assembly-CSharp` 하나로 컴파일된다.
- 아직 테스트 코드가 없다. `com.unity.test-framework` 패키지만 설치되어 있다.

## 명령어 (이 저장소에서 확인한 것만)

```bash
# 코딩 컨벤션 검사. pre-commit 훅이 실행하는 명령과 같고, 파일을 바꾸지 않는다. 통과하면 exit 0
# .sln이 없고 .slnx만 있는 PC(Visual Studio 2026)에서는 3d-team06.slnx로 바꿔 실행한다
dotnet format 3d-team06.sln --verify-no-changes --severity warn --include Assets/02.Scripts/

# Husky.Net 로컬 도구 확인 (dotnet-tools.json, husky 0.9.1)
dotnet tool list --local
```

- 솔루션 파일과 `*.csproj`는 Unity가 생성하고 git에 올리지 않는다.
  - 솔루션 형식은 편집기 연동 패키지에 따라 다르다: Rider는 `3d-team06.sln`, Visual Studio 2026은 `3d-team06.slnx`만 만든다.
  - pre-commit과 `setup.bat`은 `.sln`을 먼저 찾고, 없으면 `.slnx`로 검사한다.
  - 파일이 없으면 위 검사가 실패한다.
  - Unity에서 **Edit > Preferences > External Tools > Regenerate project files**로 다시 만든다.
- 포맷 자동 수정은 `setup.bat` 5단계가 실행한다.
  - 실행 명령: `dotnet format 3d-team06.sln --include Assets/02.Scripts/ --severity warn` (`.slnx`만 있으면 그 파일로 실행)
  - 이 명령은 **파일을 수정**한다. 작업 중에는 실행하지 않았다.
- `setup.bat`(Windows 전용, 마지막에 `pause`)이 처리하는 것: LFS 설치·pull, `dotnet tool restore`, `dotnet husky install`, UnityYAMLMerge를 git merge driver로 등록, 포맷 자동 수정
- Unity 빌드와 테스트 실행 명령은 아직 확인하지 않았다. 이 문서에 추가하지 않는다.

## 폴더 구조와 경계

```
Assets/
├─ 01.Scenes/Main/   통합 씬. 통합 담당만 수정
├─ 01.Scenes/Test/   개인 테스트 씬 (예: Test_이름.unity)
├─ 02.Scripts/       우리 코드. .editorconfig·pre-commit·Gemini 리뷰 대상은 이 폴더뿐
│  └─ Core/          공통 인터페이스·컴포넌트 (피격·패링·레이어)
├─ 03.Prefabs ~ 10.Shaders   리소스 종류별 폴더. 비어 있으면 .gitkeep 유지
├─ AssetStore/       외부 에셋. 임포트한 위치 그대로 두고 우리 코드와 섞지 않는다
├─ Settings/         URP 에셋 (PC_/Mobile_ RPAsset·Renderer)
└─ TutorialInfo/     Unity 템플릿 잔여물
```

- 작업 결과는 **프리팹**으로 넘긴다. 통합 씬 배치는 통합 담당이 한다.
- 같은 씬을 두 사람이 동시에 수정하지 않는다.
- `.meta` 파일은 원본 에셋과 반드시 함께 커밋한다. 빠지면 다른 PC에서 Missing 참조가 생긴다.
- `.claude/settings.json`이 `ProjectSettings/**` 편집을 막는다. `Library/`, `Build(s)/`, `.env*`는 읽기도 막는다.

## 핵심 아키텍처 (`Assets/02.Scripts/Core`)

여러 담당자가 공유하는 전투 계약이다. 시그니처를 바꾸면 플레이어·잡몹·엘리트·보스 코드가 모두 영향을 받는다.

### 피격

- `DamageInfo` 구조체에 담는 값: `Damage`, `HitPoint`, `HitDirection`, `IsDualBlade`(쌍검 공격 여부)
- 맞을 수 있는 대상은 `IDamageable.TakeDamage(DamageInfo)`를 구현한다.
- 공격하는 쪽은 대상의 HP를 직접 확인하지 않는다. `TakeDamage`만 호출하고, 사망 판단은 맞은 쪽이 한다(Tell, Don't Ask).

### 패링

- 판정은 **플레이어**가 하고, 결과는 **각 적**이 정한다.
- 적(잡몹·엘리트·보스)은 `IParryable`을 구현한다.
- `IsParryableAttackActive` 처리 방식:
  - 애니메이션 이벤트로 공격 판정이 시작될 때 켜고 끝날 때 끈다.
  - 빨간 예고 공격만 `true`다. 보라 예고와 기본 공격은 `false`다.
- `OnParried(in ParryContext)`를 구현할 때 지킬 것:
  - `IsParryableAttackActive`를 `false`로 바꿔 같은 공격이 두 번 패링되지 않게 한다.
  - 반환값 `ParryResult`(`Blocked`/`Staggered`/`Groggy`)로 플레이어 쪽 연출 세기(불꽃·금속음·히트스톱)를 정한다.

### 패링 누적 (`ParryStack`)

- 패링 누적 → 그로기 → 저항 시간을 관리하는 공통 `MonoBehaviour`다.
- 적 종류별로 인스펙터 값만 바꿔 쓴다: `_threshold`, `_groggyDuration`, `_resistDuration`.
  - 예시 값: 잡몹 1, 엘리트 3, 보스 5(+저항 시간)
  - 수치는 기획 확정 전 예시 값이다.
- 적의 `OnParried`는 보통 `ParryStack.Add()`의 결과를 그대로 반환한다.
- 이벤트: `StackChanged(current, threshold)`는 HUD가 구독하고, `GroggyChanged(bool)`는 그로기 진입·해제 시 발생한다.
- 페이즈를 전환할 때는 `ResetStack()`을 호출한다.

### 레이어 (`Layers`)

- `Layers`는 `ProjectSettings/TagManager.asset`의 레이어 번호 6~15를 미러링한 `const int` 모음이다.
  - Ground, Environment, Player, Enemy, PlayerAttack, EnemyAttack, Destructible, Barrier, Corpse, Trigger
- 레이어 번호나 이름 문자열을 코드에 직접 쓰지 말고 `Layers` 상수를 쓴다.
- 레이어를 추가하거나 바꿀 때는 TagManager와 함께 갱신해야 한다. 단, TagManager는 Claude가 편집할 수 없다.

## 코드 패턴 (현재 코드 기준)

- 모든 클래스는 전역 네임스페이스에 있다. `namespace`를 쓰지 않는다.
- 주석은 한국어 `//`로 쓰고, 선언 바로 위에 "무엇을 위한 것인지"를 적는다.
- 인스펙터 값은 `[SerializeField] private` + `_camelCase`로 선언하고, 외부에는 읽기 전용 `=>` 프로퍼티로 노출한다.
- 이벤트는 `event Action<...>`으로 선언하고 `?.Invoke`로 호출한다.
- 이벤트는 `OnEnable`/`OnDisable` 쌍에서 구독하고 해제한다.
- 코루틴은 핸들(`Coroutine _xxxRoutine`)을 보관한다. 다시 시작하거나 `OnDisable`이 호출될 때 `StopCoroutine`으로 정리한다.
- 작은 값 묶음은 생성자가 있는 `struct`로 만든다. 불변이면 `readonly struct`로 만들고 `in` 매개변수로 넘긴다.
- 생성자 매개변수가 많으면 한 줄에 하나씩, 닫는 `)`는 단독 줄에 쓴다.
- 매직 넘버를 쓰지 않는다. 기획 수치는 `[SerializeField]`나 `const`로 분리한다.
- `Update`에서 `Find`/`GetComponent`/할당을 반복하지 않는다. 태그·레이어·애니메이션 상태를 문자열로 반복 참조하지 않는다.

## 코딩 컨벤션 (`.editorconfig`)

- 적용 범위는 `[Assets/02.Scripts/**.cs]`뿐이다. AssetStore와 TutorialInfo 코드는 대상이 아니다.
- 모든 규칙은 `warning` 심각도다. pre-commit이 `--severity warn`로 검사하므로 **경고 하나만 있어도 커밋이 막힌다**.
  - IDE1006은 이름 규칙 위반이다. 자동 수정되지 않으므로 직접 고쳐야 한다.
  - IDE0055는 포맷 위반이다.

| 대상 | 규칙 | 예 |
|---|---|---|
| 클래스·구조체·열거형·델리게이트 | PascalCase | `ParryStack` |
| 인터페이스 | `I` + PascalCase | `IParryable` |
| 메서드·프로퍼티·이벤트 | PascalCase | `ResetStack()`, `IsGroggy`, `StackChanged` |
| private·protected 필드 | `_` + camelCase | `_groggyUntil` |
| public·internal 필드 | PascalCase | `HitPoint` |
| private `const` / private `static readonly` | PascalCase | `MaxComboCount` |
| 매개변수·지역 변수 | camelCase | `damageInfo` |
| 파일 이름이 `UI_`로 시작하는 파일의 클래스 | `UI_` + PascalCase | `UI_PlayerHpBar` |

- 이름 규칙은 위에 있는 규칙이 먼저 적용된다. 그래서 private const와 static readonly 필드는 `_` 규칙보다 PascalCase 규칙이 우선한다.
- 들여쓰기는 공백 4칸이다. 모든 여는 중괄호 `{`는 새 줄에 쓴다(Allman).
- `csharp_prefer_braces = when_multiline`: 한 줄짜리 조기 리턴(`if (x) return;`)은 중괄호를 생략할 수 있고, 여러 줄이면 중괄호를 쓴다.
- `var` 사용 규칙:
  - 타입이 오른쪽에서 바로 보일 때만 쓴다. 예: `var p = new Player();`
  - 기본 타입에는 쓰지 않는다. `var hp = 100;` 대신 `int hp = 100;`으로 쓴다.
- `int`, `string` 같은 C# 키워드를 쓴다. `Int32`, `String`은 쓰지 않는다.
- `this.`를 붙이지 않는다.
- 줄바꿈은 `.gitattributes`가 정한다: `*.cs`와 Unity YAML 파일은 `eol=lf`.

## Git 훅 (`.husky`, Husky.Net)

`core.hooksPath = .husky`로 설정되어 있다(`setup.bat`의 `dotnet husky install`이 설정).

| 훅 | 동작 |
|---|---|
| `pre-commit` | `dotnet format <.sln, 없으면 .slnx> --verify-no-changes --severity warn --include Assets/02.Scripts/`. 위반이 있으면 커밋을 막는다 |
| `commit-msg` | 정규식 `^(asset\|build\|chore\|ci\|docs\|feat\|fix\|perf\|refactor\|revert\|style\|test)(\(.+\))?!?: .+`. 맞지 않으면 커밋을 막는다 |
| `post-checkout` / `post-commit` / `post-merge` / `pre-push` | `git lfs ...`를 실행한다. `git-lfs`가 PATH에 없으면 exit 2로 실패한다 |

- `task-runner.json`에는 예제 태스크만 있다. 훅에서 `husky run`은 주석 처리되어 있어 실제로 쓰이지 않는다.
- 커밋 메시지 형식은 `type: 설명` 또는 `type(범위): 설명`이다. 설명은 한국어로 쓴다.
  - 예: `feat(player): 쌍검 전환 구현`, `asset: 잡몹 모델 임포트`
  - 에셋을 추가하거나 교체할 때는 `asset` 타입을 쓴다.
- 훅이 실패했을 때의 처리는 아래 "작업 규칙 > 커밋"을 따른다.

## 브랜치·리뷰·LFS

- `main`에는 통합된 빌드만 올린다. 작업은 브랜치에서 하고 PR로 합친다.
  - README 권장 형식: `feature/작업이름`, `fix/...`
  - 실제 원격 브랜치는 `이니셜-역할` 형식이다. 예: `JSH-Player`, `HYC-Elite`, `ONH-Boss`, `SJY-GUI-Environment`
- main 대상 PR이 열리면 GitHub Actions가 Gemini 리뷰를 실행한다(`.github/workflows/gemini-pr.yml` → `gemini-commit-review.yml`).
  - 리뷰 대상은 `Assets/02.Scripts/**/*.cs` diff뿐이다.
  - 리뷰 기준 문서는 `Docs/CodeReviewGuide.md`다.
    - 중요도: Critical/High/Medium/Low
    - 관점: Tell-Don't-Ask, 응집도·결합도, 실용적인 SOLID, C#·Unity 확인 항목
  - 코드 리뷰를 요청받으면 이 문서의 기준과 출력 형식을 따른다. 전문은 아래에서 불러온다.

@./Docs/CodeReviewGuide.md

- 바이너리 에셋(fbx, 텍스처, 오디오 등)은 LFS로 관리한다.
- Unity YAML 파일(`.unity`/`.prefab`/`.asset`/`.meta` 등)은 `merge=unityyamlmerge`로 병합한다.
- 모델이 분홍색이거나 깨져 보이면 `git lfs pull`을 실행한다.

## 작업 규칙

### 수정 전

- 관련 코드와 `.editorconfig`를 먼저 읽는다.
- 적·전투 기능은 `Core`의 인터페이스와 기존 구현 클래스를 먼저 확인하고 그 구조를 따른다.
- `Core` 계약(`IDamageable`, `IParryable`, `DamageInfo`, `ParryContext`, `ParryStack`)을 바꾸면 다른 담당자의 코드가 깨진다.
  - 변경 이유와 영향 범위를 먼저 확인한다.

### 수정 중

- 기존 필드의 이름이나 공개 범위를 한꺼번에 바꾸지 않는다.
  - 직렬화된 필드 이름이 바뀌면 씬·프리팹에 저장된 인스펙터 값이 사라진다.
- 새 인스펙터 필드는 `[SerializeField] private`으로 선언한다.
- 다음 파일은 임의로 고치지 않는다.
  - 씬(`.unity`), 프리팹, `.meta`, `ProjectSettings`: Unity 에디터가 관리하는 직렬화 파일이다.
  - `Library/`, `Temp/`, `Logs/`, `obj/`, `UserSettings/`: Unity가 생성하는 폴더다.
  - `Assets/AssetStore/` 아래 외부 에셋

### 수정 후

- `git diff`, 위 "명령어" 섹션의 포맷 검사, Unity Console 에러, Play Mode 동작을 확인하고 결과를 보고한다.
- 직접 실행하지 못한 검증은 **미확인**이라고 보고한다. Unity Console과 Play Mode 확인이 여기에 해당하는 경우가 많다.

### 커밋

- 커밋과 Push는 요청받았을 때만 한다.
- 제목은 `type: 설명` 형식으로 쓰고, 빈 줄 다음에 본문을 한 줄 이상 쓴다.
- **훅이 실패하면 원인을 보고한다.** `--no-verify` 등으로 우회하지 않는다.
