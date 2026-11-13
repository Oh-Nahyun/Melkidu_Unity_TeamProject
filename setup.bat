@echo off
chcp 65001 >nul
setlocal EnableExtensions
cd /d "%~dp0"
title 3d-team06 개발 환경 설정

echo ================================================
echo  3d-team06 개발 환경 설정
echo  Git LFS / Husky.Net 훅 / Smart Merge / 코딩 컨벤션
echo ================================================
echo.

rem ---------------------------------------------------------------
rem [1/5] Git, Git LFS
rem ---------------------------------------------------------------
echo [1/5] Git 확인
where git >nul 2>nul
if errorlevel 1 goto :no_git
git rev-parse --is-inside-work-tree >nul 2>nul
if errorlevel 1 goto :not_repo
git lfs version >nul 2>nul
if errorlevel 1 goto :no_lfs
git lfs install >nul
git lfs pull
echo   Git LFS 설정 완료
echo.

rem ---------------------------------------------------------------
rem [2/5] .NET SDK, Husky.Net
rem ---------------------------------------------------------------
echo [2/5] Husky.Net 설치
where dotnet >nul 2>nul
if errorlevel 1 goto :no_dotnet
dotnet tool restore
if errorlevel 1 goto :fail_tool
dotnet husky install
if errorlevel 1 goto :fail_tool
for /f "delims=" %%h in ('git config core.hooksPath') do set "HOOKS=%%h"
echo   커밋 훅 경로: %HOOKS%
echo   이제 커밋할 때 코딩 컨벤션 검사와 커밋 메시지 검사가 자동으로 실행됩니다.
echo.

rem ---------------------------------------------------------------
rem [3/5] Unity Smart Merge (프로젝트 버전에 맞는 UnityYAMLMerge 연결)
rem ---------------------------------------------------------------
echo [3/5] Unity Smart Merge 연결
set "UNITY_VER="
for /f "tokens=2" %%v in ('findstr /b "m_EditorVersion:" "ProjectSettings\ProjectVersion.txt"') do set "UNITY_VER=%%v"
if not defined UNITY_VER goto :merge_skip
set "YAMLMERGE=%ProgramFiles%\Unity\Hub\Editor\%UNITY_VER%\Editor\Data\Tools\UnityYAMLMerge.exe"
if not exist "%YAMLMERGE%" goto :merge_skip
set "YAMLMERGE=%YAMLMERGE:\=/%"
git config merge.unityyamlmerge.name "Unity SmartMerge"
git config merge.unityyamlmerge.driver "'%YAMLMERGE%' merge -p %%O %%B %%A %%A"
git config merge.unityyamlmerge.recursive binary
echo   Unity %UNITY_VER% 의 UnityYAMLMerge 연결 완료
goto :merge_done
:merge_skip
echo   UnityYAMLMerge를 찾지 못해 건너뜁니다. Unity Hub 기본 경로에 프로젝트 버전 %UNITY_VER% 이 설치되어 있는지 확인하세요.
:merge_done
echo.

rem ---------------------------------------------------------------
rem [4/5] 솔루션 파일 확인 (pre-commit 검사에 필요)
rem ---------------------------------------------------------------
echo [4/5] 솔루션 파일 확인
rem Rider는 .sln, Visual Studio 2026은 .slnx만 만든다. .sln을 먼저 찾는다 (pre-commit과 같은 순서)
set SOLUTION=3d-team06.sln
if exist "%SOLUTION%" goto :sln_ok
set SOLUTION=3d-team06.slnx
if exist "%SOLUTION%" goto :sln_ok
echo   3d-team06.sln / 3d-team06.slnx 파일이 없습니다.
echo   유니티에서 이 프로젝트를 열고 Edit - Preferences - External Tools 에서
echo   Regenerate project files 를 누른 뒤 이 파일을 다시 실행하세요.
echo   이 파일이 없으면 커밋할 때 코딩 컨벤션 검사가 실패합니다.
goto :done
:sln_ok
echo   %SOLUTION% 확인 완료
echo.

rem ---------------------------------------------------------------
rem [5/5] 코딩 컨벤션 자동 적용 (Assets/02.Scripts 만 대상)
rem ---------------------------------------------------------------
echo [5/5] 코딩 컨벤션 적용 중... 처음에는 1~2분 걸릴 수 있습니다.
dotnet format %SOLUTION% --include Assets/02.Scripts/ --severity warn
echo.
echo   자동으로 고쳐진 파일:
git status --short -- Assets/02.Scripts
echo.
echo   남은 규칙 위반 확인 - 이름 규칙 등은 자동으로 고쳐지지 않으니 직접 수정하세요.
dotnet format %SOLUTION% --include Assets/02.Scripts/ --severity warn --verify-no-changes
if errorlevel 1 goto :format_left
echo   남은 위반 없음. 바로 커밋할 수 있습니다.
goto :done
:format_left
echo.
echo   위 경고를 고친 뒤 커밋하세요. 고치지 않으면 커밋이 막힙니다.
goto :done

rem ---------------------------------------------------------------
:no_git
echo   Git이 설치되어 있지 않습니다. https://git-scm.com 에서 설치 후 다시 실행하세요.
goto :fail
:not_repo
echo   이 파일은 3d-team06 저장소 최상위 폴더에 두고 실행해야 합니다.
goto :fail
:no_lfs
echo   Git LFS를 찾지 못했습니다. Git for Windows를 최신 버전으로 설치하면 함께 설치됩니다.
goto :fail
:no_dotnet
echo   .NET SDK가 없습니다. https://dotnet.microsoft.com/download 에서 .NET 8 SDK 이상을 설치 후 다시 실행하세요.
goto :fail
:fail_tool
echo   Husky.Net 설치에 실패했습니다. 인터넷 연결과 dotnet-tools.json 파일을 확인하세요.
goto :fail

:fail
echo.
echo 설정이 중단되었습니다.
pause
exit /b 1

:done
echo.
echo ================================================
echo  완료
echo  커밋 메시지 형식: type: 설명   예^) feat: 쌍검 전환 구현
echo  type: feat fix refactor style docs test chore asset build ci perf revert
echo ================================================
pause
exit /b 0
