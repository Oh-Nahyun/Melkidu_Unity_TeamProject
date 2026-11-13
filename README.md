# 멜키두 (Melkidu)

> 한손검으로 모으고, 쌍검으로 쓸어버리고, 패링으로 이어가는 전투

오염된 중세 마을의 붉은 밤을 구역마다 정화해 새벽으로 되돌리는 싱글 플레이 3D 액션·핵앤슬래시입니다.

| 항목 | 내용 |
|---|---|
| 팀 | 6퀴즈 (5명) |
| 장르 | 싱글 플레이 3D 액션·핵앤슬래시 |
| 시점 | 3인칭 숄더뷰 |
| 엔진 | Unity 6 + URP |
| 플랫폼 | PC (키보드·마우스) |

## 일정

| 단계 | 기간 | 목표 |
|---|---|---|
| 프로토타입 | 11/6 ~ 11/16 | 이동·공격·패링, 스테이지 1·2·보스전 기본 전투 흐름 |
| 알파 | 11/17 ~ 11/22 | 타격감·사운드·조명·카메라 보강, 타이틀부터 클리어까지 통합 검증 |
| 베타 | 11/23 ~ 11/26 | 실제 빌드 테스트, 버그 수정, 최적화, 다른 PC 실행 확인 |

- 프로토타입 발표: 11/17 12:30
- 최종 발표: 11/27 15:00

## 역할

| 이름 | 담당           | 대표 결과물 |
|---|----------------|---|
| 정성훈 | 플레이어       | 이동·카메라·공격·패링·쌍검 전환 |
| 김상곤 | 일반몹·PM·통합 | 무리 AI·웨이브·공통 피격 기반·통합 빌드 |
| 황유찬 | 엘리트         | 엘리트 이동·공격 패턴·전조·페이즈 |
| 오나현 | 보스           | 보스 패턴·그로기·2페이즈 전투 |
| 성주열 | UI·환경        | HUD·메뉴·맵·정화 연출 |

---

## 처음 시작하기

### 1. 설치할 것

- [Git for Windows](https://git-scm.com) (Git LFS 포함)
- [.NET 8 SDK 이상](https://dotnet.microsoft.com/download)
- Unity Hub + 프로젝트 버전의 Unity 6
  - 정확한 버전은 `ProjectSettings/ProjectVersion.txt`의 `m_EditorVersion`을 확인하세요.
  - **팀원 모두 같은 버전**을 써야 합니다.

### 2. 받기

```bash
git lfs install
git clone <저장소 주소>
```

### 3. 유니티로 한 번 열기

1. Unity Hub에서 **Add > Add project from disk**로 저장소 폴더를 엽니다. 처음에는 몇 분 걸립니다.
2. **Edit > Preferences > External Tools**에서 **Regenerate project files**를 누릅니다.
   - Rider를 쓰면 `3d-team06.sln`, Visual Studio 2026을 쓰면 `3d-team06.slnx`가 만들어집니다. 둘 다 없으면 커밋할 때 코드 검사가 실패합니다.

### 4. `setup.bat` 실행

저장소 최상위 폴더의 `setup.bat`을 더블클릭합니다.

- Git LFS 설정
- Husky.Net 커밋 훅 연결 (코딩 컨벤션 검사, 커밋 메시지 검사)
- Unity Smart Merge 연결 (씬·프리팹 병합 도구)
- 코딩 컨벤션 자동 적용

여러 번 실행해도 괜찮습니다. 커밋 전에 코드 정리가 필요하면 다시 실행하세요.

---

## 폴더 구조

```
Assets/
├─ 01.Scenes/
│  ├─ Main/        통합 씬 (통합 담당만 수정)
│  └─ Test/        개인 테스트 씬
├─ 02.Scripts/     우리 코드 (코딩 컨벤션 검사 대상)
│  └─ Core/        공통 인터페이스·매니저 (IDamageable 등)
├─ 03.Prefabs/
├─ 04.Images/
├─ 05.Models/
├─ 06.Sounds/
├─ 07.Animations/
├─ 08.Fonts/
├─ 09.Materials/
├─ 10.Shaders/
└─ Settings/       URP 설정
```

- 에셋 스토어 에셋은 임포트한 위치 그대로 두고, 우리 코드와 섞지 않습니다.
- 빈 폴더에는 `.gitkeep`을 넣어 둡니다. 폴더가 비면 GitHub에 `.meta`만 올라가기 때문입니다.

---

## 작업 규칙

### 씬과 프리팹

- **같은 씬을 두 사람이 동시에 수정하지 않습니다.** 씬 파일은 충돌이 나면 고치기 어렵습니다.
- 각자 테스트는 `01.Scenes/Test/` 안에 자기 이름 씬(예: `Test_정성훈.unity`)을 만들어서 합니다.
- 작업 결과는 **프리팹**으로 만들어 넘기고, 통합 씬에는 통합 담당이 배치합니다.
- `.meta` 파일은 **반드시 같이 커밋**합니다. 빠지면 다른 사람 PC에서 참조가 깨집니다(Missing).

### 브랜치

- `main`: 통합된 빌드만 올립니다.
- 작업은 `feature/작업이름` 브랜치에서 하고 Pull Request로 합칩니다.
  - 예: `feature/player-parry`, `feature/boss-groggy`, `fix/grunt-wave-spawn`

### 커밋 메시지

커밋할 때 형식을 자동으로 검사합니다. 형식이 맞지 않으면 커밋이 막힙니다.

```
type: 설명
type(범위): 설명
```

| type | 용도 |
|---|---|
| `feat` | 새 기능 |
| `fix` | 버그 수정 |
| `refactor` | 동작 변화 없는 코드 정리 |
| `style` | 포맷·공백 등 |
| `asset` | 에셋 추가·교체 |
| `docs` | 문서 |
| `test` | 테스트 |
| `chore` | 설정·도구 |
| `build` / `ci` | 빌드·CI |
| `perf` | 성능 개선 |
| `revert` | 되돌리기 |

예시:

```
feat(player): 쌍검 전환 구현
fix(boss): 그로기 중 패턴이 실행되는 문제 수정
asset: 잡몹 모델과 애니메이션 임포트
```

---

## 코딩 컨벤션

`Assets/02.Scripts` 안의 코드에만 적용됩니다. 규칙은 `.editorconfig`에 있고, 커밋할 때 자동으로 검사합니다.

| 대상 | 규칙 | 예 |
|---|---|---|
| 클래스·구조체·열거형·델리게이트 | PascalCase | `PlayerController` |
| 인터페이스 | `I` + PascalCase | `IDamageable` |
| 메서드·프로퍼티·이벤트 | PascalCase | `TakeDamage()`, `IsDead` |
| private·protected 필드 | `_` + camelCase | `_currentHp` |
| public·internal 필드 | PascalCase | `MaxHp` |
| private const, private static readonly | PascalCase | `MaxComboCount` |
| 매개변수·지역 변수 | camelCase | `damageAmount` |
| `UI_`로 시작하는 파일의 클래스 | `UI_` + PascalCase | `UI_PlayerHpBar` |

그 밖의 규칙:

- 들여쓰기는 공백 4칸, 여는 중괄호 `{`는 새 줄에 씁니다.
- `this.`는 생략합니다.
- `Int32`, `String` 대신 `int`, `string`을 씁니다.
- `var`는 타입이 오른쪽에서 바로 보일 때만 씁니다.
  - `var player = new Player();` 는 허용, `var hp = 100;` 은 `int hp = 100;` 으로 씁니다.
- 한 줄짜리 조기 리턴은 중괄호를 생략해도 되고, 여러 줄이면 중괄호를 씁니다.

포맷은 `setup.bat`이 자동으로 고쳐 주지만, **이름 규칙 위반은 직접 고쳐야 합니다.**

---

## 문제 해결

| 증상 | 해결 |
|---|---|
| 커밋할 때 `3d-team06.sln ... 없습니다` | 유니티에서 **Regenerate project files** 실행 (`.sln`이나 `.slnx` 중 하나가 있어야 함) |
| 커밋할 때 `dotnet` 명령을 찾을 수 없음 | .NET SDK 설치 후 `setup.bat` 다시 실행 |
| 커밋 메시지 형식 오류 | `feat: 설명`처럼 type과 콜론, 공백을 넣기 |
| 코드 검사 실패 (`--verify-no-changes`) | `setup.bat` 실행 후, 남은 이름 규칙 경고를 직접 수정 |
| 모델·텍스처가 분홍색이거나 깨짐 | `git lfs install` 후 `git lfs pull` |
| 씬·프리팹에 `Missing` 참조 | 누군가 `.meta`를 빼고 커밋했는지 확인 |
