# Gunsaw Mobile 멀티플레이 이식 (v0.3-mobile-v3.0)

원본: [Pan4ur/Gunsaw-Multiplayer-Mod](https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod) 0.5.3
(커밋은 `GunsawMultiplayer/UPSTREAM_COMMIT.txt`), 라이선스 **GPL-3.0**.

> GPL-3.0 모드를 APK에 포함해 배포하면, 그 APK에 들어간 코드(이 포크와 이를 링크하는
> 게임 쪽 코드)의 소스도 GPL-3.0으로 공개해야 한다. 배포 전에 확인할 것.

## 왜 그대로는 안 되나

PC 모드는 BepInEx + HarmonyX가 **실행 중에** 게임 메서드를 바꿔치기(detour)한다.
Android IL2CPP는 C#을 미리 C++로 변환하므로 런타임 detour가 불가능하다.

## 구조

| 부분 | 위치 | 역할 |
|---|---|---|
| 모드 포크 | `GunsawMultiplayer/` | 원본 + `HG_MOBILE` 수정 (아래) |
| 위버 | `Weaver/` → `Tools/GunsawWeaver/` | 빌드 시점 Harmony 적용 |
| 런타임 shim | `Shims/BepInEx`, `Shims/Harmony` | IL2CPP용 `BepInEx.dll` / `0Harmony.dll` 대체 |
| Unity 연동 | `Assets/GunsawMobile/Editor/HGGunsawMultiplayerWeave.cs` | 플레이어 빌드 중 위버 실행 |
| 부트스트랩 | `Assets/GunsawMobile/Scripts/Multiplayer/GunsawMultiplayerBootstrap.cs` | BepInEx chainloader 대신 플러그인 생성 |

### GunsawWeaver 동작
1. Unity MonoBleedingEdge(`mono.exe`)에서 실행. 실제 HarmonyX를 로드한다.
2. `PatchManager.ResolvePatcher`에 기록용 패처를 꽂고 모드의 모든 `[HarmonyPatch]` 클래스를 처리.
   HarmonyX가 prefix/postfix/finalizer/transpiler를 합친 메서드 본문(Cecil)을 만들지만 detour는 하지 않는다.
3. 그 본문을 Cecil로 **플레이어용** `Assembly-CSharp.dll` / `UnityEngine.UI.dll`의 원본 메서드에 써 넣는다
   (자기 어셈블리 참조는 로컬 정의로, 외부 참조는 정확한 값/참조 타입으로 재작성).
4. 엔진 타입(네이티브) 패치는 **호출 지점 리다이렉트**: `HGEngineHooks`의 `[HGCallSiteRedirect]` 메서드로
   게임/UGUI/모드 안의 호출을 바꾼다 (GameObject 생성자, FindGameObjectWithTag, Application.Quit, Debug.LogError).
5. 이미 위빙된 어셈블리(마커 타입 `HGSoft.GunsawWeaver.WovenMarker`)는 다시 위빙하지 않는다.

현재 결과: 패치 클래스 184/184, 메서드 142개, 리다이렉트 호출 지점 159개, Mono JIT 검사 7.8k 메서드 통과.

### HG_MOBILE 수정 (모드 포크)
- 입력: `Input.GetKey*` 등 → `HGInput` (터치 가상 키). 채팅 중 키 삼키기는 `HGInput.KeyFilter`.
- 터치 MP 버튼: CHAT / PLAYERS(누르고 있기) / MARK / LAMP / SPRAY / WHINE (`Mobile/HGMobileMultiplayerControls.cs`).
- 채팅: 소프트 키보드 완료 = 전송, 취소/뒤로 = 닫기.
- 제외: Discord RPC, PC용 GitHub 업데이트 확인, 커서 패치, 헤드리스 서버 전용 패치.
- 설정 파일: `<persistentDataPath>/BepInEx/config/com.gunsaw.multiplayer.cfg` (PC와 같은 형식).

## 빌드

```powershell
# 1) Unity가 스크립트를 한 번 컴파일한 상태여야 함 (프로젝트 열기 또는 -batchmode -quit)
powershell -ExecutionPolicy Bypass -File MultiplayerPort\build_mp.ps1
# 2) APK (ARM64 + ARMv7)
BUILD_ANDROID_RELEASE.bat
```

`build_mp.ps1`: shim/위버/모드 빌드 → 에디터 어셈블리로 시험 위빙 → shim이 모든 참조를 덮는지 검사 →
`Assets/GunsawMobile/Multiplayer/Plugins`와 `Tools/GunsawWeaver` 설치.
APK 빌드 중 위빙 로그는 `BuildLogs/multiplayer-weave.txt`.

## 업스트림 갱신
1. 새 원본을 `GunsawMultiplayer/`에 덮어쓰되 `Mobile/` 폴더와 `#if HG_MOBILE` 블록을 유지.
2. `build_mp.ps1` 실행 → `NOT WOVEN` / `FAILED` / `MISSING` 이 0인지 확인.
3. 새 엔진 타입 패치가 생기면 `HGEngineHooks`에 리다이렉트 훅 추가.

## 에디터 플레이 모드
에디터에서는 위빙되지 않은 Assembly-CSharp를 쓰므로 패치가 적용되지 않는다(로비 UI 정도만 동작).
실제 멀티 동작은 APK에서 확인.
