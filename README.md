# Reward And Map Undo (Slay the Spire 2 mod)

**English** | [한국어](#한국어)

Undo / redo your **Ancient reward choice** and your **map path choice**.

The in-game text follows the game language: Korean when the game is set to Korean, English otherwise.

## Usage

### Arrow buttons
- **Map screen**: a ◀ (undo) / ▶ (redo) pair at the bottom centre.
- **Ancient room**: after you pick the reward, a ◀ / ▶ pair appears just above the "Proceed" bar, so you can undo without opening the map. The arrows are hidden before you choose (and again right after undoing, so they never cover the reward options).
- Both arrows are always shown together; an arrow with nothing to do is dimmed. Hover an arrow to see what it will undo/redo.

### What undo does
- **Ancient reward**: goes back to the moment you entered the Ancient's room, so you can choose again (the options are the same).
- **Map path**: goes back to just before you travelled. Everything you got in the new room (cards, gold, relics, HP changes) is reverted.
  - If the previous room was a combat: you return to the end of that combat (reward screen).
  - If it was a shop / rest site / treasure room: you return to the moment you entered it (the same point the game's own "Save & Quit → Continue" uses).
- **Redo** (▶) cancels the undo and brings back the state you were in. Making a new choice after undoing discards the redo.
- Only the **most recent choice** can be undone/redone. For example, if you chose an Ancient reward and then travelled to the next node, only that travel can be undone.
- The run's RNG is restored too, so choosing the same node again gives the same enemies and the same rewards.

### Hotkeys
**Settings → Input** gets two new rows, `Undo reward/map` and `Redo reward/map`. They are unbound by default; bind any key you like. (If you also use *Undo And Restart*, avoid ← → F5, which that mod uses.)

### Mod settings
Select this mod in the game's **Mods** menu to open its settings panel (changes are saved immediately).

| Setting | Default |
|---|---|
| Enable Ancient reward undo | On |
| Enable map path undo | On |
| Show ◀ ▶ arrow buttons on the map | On |
| Show ◀ ▶ arrow buttons in the Ancient room (after choosing) | On |

Files:
- Settings: `%AppData%\SlayTheSpire2\mod_configs\RewardAndMapUndo.json`
- Undo history: `%AppData%\SlayTheSpire2\RewardAndMapUndo\history.json` — kept across restarts, so undo still works after quitting and pressing "Continue". A new run ignores the previous run's history.

### Notes
- Singleplayer only.
- Each release has one zip **per game version** (e.g. `STS2-v0.111.1`, `STS2-v0.115.0`). Download the one that matches your game version.

## Install

1. Check your game version (top-right of the main menu, e.g. `v0.115.0`), then download `RewardAndMapUndo-v<mod version>-STS2-v<game version>.zip` for that version from [Releases](../../releases).
2. Extract it and put the `RewardAndMapUndo` folder into `Slay the Spire 2/mods/`:
   ```
   Slay the Spire 2/
     mods/
       RewardAndMapUndo/
         RewardAndMapUndo.dll
         RewardAndMapUndo.json
   ```

## How it works

The game auto-saves `current_run.save` when you enter a room, when a combat ends and when an Ancient event is finished.
After every save this mod keeps an exact copy of that file, and right before you commit a choice (travelling to a map node / finishing an Ancient) it records the copy from before the choice.
Undo writes that copy back to `current_run.save` and reloads the run in the same order as the main menu's "Continue".
Because the file is copied as-is, data that other mods store inside the save file (RitsuLib-based mods, HextechRunes, …) is reverted along with the run.

## Compatibility

- Harmony patches never skip the original method (void Prefix / Postfix only), and every patch body is wrapped in try/catch so a failure cannot block the game.
- Hotkey actions use mod-specific names and have no default key, so they don't collide with vanilla or other mods' keys.
- Tested alongside Undo And Restart, HextechRunes, RitsuLib, BaseLib, Skin Changer and others.

## For developers

> Players don't need this — just install the release zip (or subscribe on the Steam Workshop).
> This section is for building the mod DLL from the source code yourself.

Requirements: .NET 9 SDK and an installed copy of Slay the Spire 2.

```sh
cd src
dotnet build -c Release                  # -> dist/RewardAndMapUndo/
dotnet build -c Release -p:Deploy=true   # also copies into the game's mods folder (close the game first)
# game in another location:
dotnet build -c Release -p:GameDir="D:\SteamLibrary\steamapps\common\Slay the Spire 2"
```

**Per-game-version release zips.** Each zip is built against one game version. Copy that version's `sts2.dll`, `GodotSharp.dll` and `0Harmony.dll` from `data_sts2_windows_x86_64` into `ref/<version>/` (git-ignored; game files are not redistributed) and build with the command below. It writes `dist/RewardAndMapUndo-v<mod version>-STS2-v<game version>.zip` and sets the packaged manifest's `min_game_version` to that game version. When the game updates, add a new release for the new version; earlier releases are left unchanged.

```sh
dotnet build -c Release -p:GameRef=0.115.0
```

**Checking binary compatibility.** A successful build against a newer `sts2.dll` does not prove that an already-built DLL still runs on it: if the game changes a member's signature (e.g. a property's type), the old DLL fails at run time. `tools/CompatCheck` compares every game member the mod DLL uses, by exact signature, with each given `sts2.dll`:

```sh
dotnet run --project tools/CompatCheck -- dist/0.111.1/RewardAndMapUndo/RewardAndMapUndo.dll ref/0.111.1/sts2.dll ref/0.115.0/sts2.dll
```

Members the mod reaches by name (reflection, Harmony patch targets) are not covered and must be checked in the decompiled game code.

APIs that only exist in newer versions are accessed by reflection with a fallback (see `IsChangingRooms` in `UndoHistory.cs`), and each Harmony patch is applied separately so a missing target only disables that one feature.

---

# 한국어

[English](#reward-and-map-undo-slay-the-spire-2-mod) | **한국어**

**고대의 존재 보상 선택**과 **맵 경로 선택**을 되돌리기 / 다시하기 할 수 있는 모드입니다.

게임 안 문구는 게임 언어를 따릅니다. 게임이 한국어면 한국어, 그 외 언어면 영어로 나옵니다.

## 사용법

### 화살표 버튼
- **맵 화면**: 아래 가운데에 ◀(되돌리기) / ▶(다시하기)가 나옵니다.
- **고대의 존재 화면**: 보상을 고르면 "진행" 바로 위에 ◀ / ▶가 나타나서, 맵을 열지 않고도 되돌릴 수 있습니다. 보상을 고르기 전에는 보이지 않습니다(되돌린 직후에도 보상 선택지를 가리지 않도록 숨겨집니다).
- ◀ ▶는 항상 함께 보이며, 할 수 있는 것이 없으면 어둡게 표시됩니다. 마우스를 올리면 무엇을 되돌리는지/다시하는지 알려줍니다.

### 되돌리기 동작
- **고대의 존재 보상**: 고대의 존재 방에 막 들어온 상태로 돌아가 다시 고를 수 있습니다(선택지는 같음).
- **맵 경로**: 이동 직전 상태로 돌아갑니다. 새 방에서 얻은 것(카드, 골드, 유물, 체력 변화)도 모두 되돌아갑니다.
  - 직전 방이 전투였다면: 전투 종료 직후(보상 화면)로 돌아갑니다.
  - 직전 방이 상점/휴식처/보물방이었다면: 그 방에 들어온 직후로 돌아갑니다(게임의 "저장 후 종료 → 이어하기"와 같은 시점).
- **다시하기**(▶)는 되돌리기를 취소하고 원래 상태로 돌아갑니다. 되돌린 뒤 새로운 선택을 하면 다시하기 기록은 사라집니다.
- **가장 최근 선택 1개만** 되돌리기/다시하기 할 수 있습니다. 예를 들어 고대의 존재 보상을 고르고 다음 칸으로 이동했다면, 되돌릴 수 있는 건 그 이동뿐입니다.
- 런의 난수(RNG)도 함께 되돌아가므로, 같은 칸을 다시 고르면 같은 적·같은 보상이 나옵니다.

### 단축키
**설정 → 입력** 화면에 `보상·맵 되돌리기` / `보상·맵 다시하기` 항목이 추가됩니다. 기본은 지정 안 됨이며, 원하는 키를 직접 지정하세요. (*Undo And Restart* 모드를 함께 쓴다면 그 모드가 쓰는 ← → F5 키는 피하세요.)

### 모드 설정
게임 **모드** 메뉴에서 이 모드를 선택하면 설정 패널이 나옵니다(변경 즉시 저장).

| 설정 | 기본값 |
|---|---|
| 고대의 존재 보상 되돌리기 사용 | 켜짐 |
| 맵 이동 되돌리기 사용 | 켜짐 |
| 맵 화면에 ◀ ▶ 화살표 버튼 표시 | 켜짐 |
| 고대의 존재 화면에 ◀ ▶ 화살표 버튼 표시 (보상 선택 후) | 켜짐 |

파일:
- 설정: `%AppData%\SlayTheSpire2\mod_configs\RewardAndMapUndo.json`
- 되돌리기 기록: `%AppData%\SlayTheSpire2\RewardAndMapUndo\history.json` — 게임을 껐다 켜고 "이어하기"를 해도 남아 있습니다. 새 런을 시작하면 이전 런의 기록은 쓰지 않습니다.

### 알아둘 점
- 싱글플레이 전용입니다.
- 릴리즈마다 **게임 버전별 zip**이 있습니다(예: `STS2-v0.111.1`, `STS2-v0.115.0`). 내 게임 버전에 맞는 것을 받으세요.

## 설치

1. 게임 버전을 확인하고(메인 메뉴 오른쪽 위, 예: `v0.115.0`), [Releases](../../releases)에서 그 버전의 `RewardAndMapUndo-v<모드 버전>-STS2-v<게임 버전>.zip`을 받습니다.
2. 압축을 풀어 `RewardAndMapUndo` 폴더를 `Slay the Spire 2/mods/` 안에 넣습니다.
   ```
   Slay the Spire 2/
     mods/
       RewardAndMapUndo/
         RewardAndMapUndo.dll
         RewardAndMapUndo.json
   ```

## 동작 원리

게임은 방 입장, 전투 종료, 고대의 존재 이벤트 종료 때 `current_run.save`에 자동 저장합니다.
이 모드는 저장이 끝날 때마다 그 파일 내용을 그대로 복사해 두고, 맵 이동이나 고대의 존재 선택이 확정되기 직전의 사본을 기록합니다.
되돌리기를 하면 그 사본을 `current_run.save`에 다시 쓰고, 메인 메뉴의 "이어하기"와 같은 순서로 런을 다시 불러옵니다.
파일을 그대로 쓰기 때문에, 세이브 파일에 자체 데이터를 넣는 다른 모드(RitsuLib 기반 모드, HextechRunes 등)의 데이터도 함께 되돌아갑니다.

## 호환성

- 모든 Harmony 패치는 원본 메서드를 건너뛰지 않습니다(void Prefix / Postfix만 사용). 패치 본문은 try/catch로 감싸 오류가 게임 진행을 막지 않게 했습니다.
- 단축키 액션 이름은 모드 고유 이름이고 기본 키가 없어서, 바닐라나 다른 모드의 키와 겹치지 않습니다.
- Undo And Restart, HextechRunes, RitsuLib, BaseLib, Skin Changer 등과 함께 쓰는 상황에서 확인했습니다.

## 개발자용

> 모드를 쓰기만 하는 경우에는 필요 없습니다. 릴리즈 zip을 설치하거나 스팀 창작마당에서 구독하면 됩니다.
> 이 부분은 소스 코드로 모드 DLL을 직접 빌드하려는 경우를 위한 안내입니다.

필요 사항: .NET 9 SDK, Slay the Spire 2 설치.

```sh
cd src
dotnet build -c Release                  # -> dist/RewardAndMapUndo/
dotnet build -c Release -p:Deploy=true   # 게임 mods 폴더에도 복사 (게임을 끈 상태에서)
# 게임이 다른 위치에 있을 때:
dotnet build -c Release -p:GameDir="D:\SteamLibrary\steamapps\common\Slay the Spire 2"
```

**게임 버전별 릴리즈 zip.** zip마다 한 게임 버전을 기준으로 빌드합니다. 그 버전의 `data_sts2_windows_x86_64`에서 `sts2.dll`, `GodotSharp.dll`, `0Harmony.dll`을 `ref/<버전>/`에 복사하고(git에는 올리지 않음, 게임 파일은 재배포하지 않음) 아래 명령으로 빌드하면 `dist/RewardAndMapUndo-v<모드 버전>-STS2-v<게임 버전>.zip`이 만들어지고, zip 안 모드 정보의 `min_game_version`이 그 게임 버전으로 설정됩니다. 게임이 업데이트되면 새 버전용 릴리즈를 새로 추가하고, 이전 릴리즈는 수정하지 않습니다.

```sh
dotnet build -c Release -p:GameRef=0.115.0
```

**바이너리 호환성 검사.** 새 `sts2.dll` 기준으로 빌드가 된다고 해서, 이미 빌드한 DLL이 그 버전에서 실행된다는 보장은 없습니다. 게임이 멤버의 형식(예: 속성 타입)을 바꾸면 예전 DLL은 실행 중에 오류가 납니다. `tools/CompatCheck`는 모드 DLL이 쓰는 게임 멤버를 이름과 형식까지 각 `sts2.dll`과 비교합니다.

```sh
dotnet run --project tools/CompatCheck -- dist/0.111.1/RewardAndMapUndo/RewardAndMapUndo.dll ref/0.111.1/sts2.dll ref/0.115.0/sts2.dll
```

이름(리플렉션, Harmony 패치 대상)으로 찾는 멤버는 이 도구가 검사하지 않으므로, 디컴파일한 게임 코드에서 따로 확인해야 합니다.

새 버전에만 있는 기능은 리플렉션으로 찾고 없으면 건너뜁니다(`UndoHistory.cs`의 `IsChangingRooms` 참고). Harmony 패치는 하나씩 따로 적용해서, 대상이 없어지면 그 기능만 꺼집니다.

---

## License / 라이선스

[MIT](LICENSE) © 2026 wldn7601
