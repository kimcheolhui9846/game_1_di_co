# RE:ORDER

RE:ORDER는 행동 순서를 바꿔 생존자를 구조하는 턴제 게임입니다. Unity와 Godot 양쪽에서 임시 전신 실루엣으로 첫 작전의 일반 상황을 플레이할 수 있습니다. 지연 저항과 Windows 배포 빌드는 아직 포함하지 않았습니다.

## 바로 실행하기

**Unity**에서는 Hub의 Projects에서 디스크에 있는 프로젝트를 추가합니다. 저장소 안의 **`Unity` 폴더**를 선택하고 에디터 **6000.7.1f1**로 여세요. 처음에는 패키지 가져오기가 끝날 때까지 기다립니다. Project 창에서 `Assets/Reorder/Scenes/FirstOperation.unity`를 열고 **Play**를 누르세요. [Unity 검증 방법](Unity/README.md)

**Godot**에서는 Windows용 Godot 4.5.1 일반판으로 저장소 루트의 `project.godot`을 가져온 뒤 **F5**로 시작하세요.

상단에서 워든의 폐쇄 예정 위치를 확인하세요. 하단의 명령을 누르면 예상 순서가 표시됩니다. **명령 확정**을 누르기 전까지는 조작권이 줄지 않습니다.

| 동작 | 마우스 | 키보드 |
|---|---|---|
| 선택 또는 변경 | 원하는 명령 | 1, 2, 3 |
| 선택 취소 | 취소 | Esc |
| 명령 실행 | 명령 확정 | Enter |
| 결과 확인 후 다시 시작 | 재도전 | R |

처음 플레이하는 분은 여기까지만 읽고 도전해 보세요.

<details>
<summary>첫 작전 규칙과 해결 방법</summary>

## 첫 작전 '격리문이 닫히기 전 한 칸'

격리문이 닫히기 전에 끝내야 하는 긴급 구조 작전입니다. 행동 순서를 바꾸고 약점 관측 직후의 기회를 살려 즉시 구조에 성공하는 것이 목표입니다.

처음 행동 순서는 루시드(`lucid`), 아리아(`aria`), 워든(`warden`), 레이븐(`raven`)입니다. 이대로 진행하면 레이븐보다 워든의 차례가 먼저 옵니다. 워든은 차례가 오는 즉시 자동으로 격리문을 폐쇄하며 작전은 실패합니다.

루시드는 조작권 1회를 사용해 지연 명령으로 워든을 뒤로 미루거나 우회 실행으로 레이븐을 앞으로 당길 수 있습니다. 어느 쪽을 골라도 순서는 루시드, 아리아, 레이븐, 워든이 됩니다. 이어서 아리아가 약점 관측을 하고 레이븐이 제압하면 구조에 성공합니다.

일반 상황에서 가능한 8가지 행동 경로 중 2가지로 구조에 성공합니다. 나머지 6가지에서는 워든이 격리문을 닫습니다.

## 조작

하단 명령은 현재 행동할 수 있는 인물에 따라 바뀝니다.

| 행동하는 인물 | 행동 | 행동 ID | 내용 |
| --- | --- | --- | --- |
| 루시드 | 지연 명령 | `delay` | 조작권 1회를 사용해 워든의 순서를 늦춥니다. |
| 루시드 | 우회 실행 | `bypass` | 조작권 1회를 사용해 레이븐의 순서를 앞당깁니다. |
| 루시드 | 차례 넘김 | `pass` | 조작권을 쓰지 않고 차례를 넘깁니다. |
| 아리아 | 약점 관측 | `observe` | 대상의 약점을 관측합니다. |
| 아리아 | 일반 공격 | `attack` | 공격합니다. |
| 레이븐 | 제압 | `suppress` | 약점 관측 직후에만 선택해 즉시 구조합니다. |
| 레이븐 | 일반 공격 | `attack` | 작전은 실패로 이어집니다. |

</details>

## 개발 구조

`main.tscn`이 첫 화면입니다. `ui/mission.gd`가 버튼과 타임라인을 그리고 `ui/platform.gd`가 전신과 격리문을 표시합니다. `ui/turn_input.gd`는 명령을 고를 때 차례 번호를 보관합니다. 실제 판정은 `battle/operation.gd`에서 처리합니다.

- `preview(action, expected_revision)`는 행동을 확정하기 전에 결과 순서를 보여 줍니다. 미리보기를 버리면 취소되며 게임 상태는 바뀌지 않습니다.
- `commit(action, expected_revision)`은 행동을 다시 검사한 뒤 확정합니다. 잘못된 행동이나 이전 상태를 기준으로 한 입력은 거부합니다.
- `restart()`는 처음 상태로 되돌립니다. 다시 시작하기 전의 입력은 더 이상 사용할 수 없습니다.
- `snapshot()`은 현재 순서, 행동할 인물, 선택할 수 있는 행동, 결과와 기록을 알려 줍니다.

## Godot 실행과 검증

PowerShell에서 저장소 루트로 이동한 뒤 실행합니다. `$Godot`에는 Godot 4.5.1 콘솔 실행 파일의 절대 경로를 넣습니다. 아래 경로는 예시이므로 설치 위치에 맞게 바꿔 주세요.

```powershell
$Godot = "C:\Tools\Godot\Godot_v4.5.1-stable_win64_console.exe"

& $Godot --headless --path . --import
$LASTEXITCODE

& $Godot --headless --path . --script res://tests/test_operation.gd
$LASTEXITCODE
& $Godot --headless --path . --script res://tests/test_turn_input.gd
$LASTEXITCODE
& $Godot --headless --path . --script res://tests/test_mission.gd --quit-after 600
$LASTEXITCODE

# 화면에서 직접 플레이
& $Godot --path .
```

다음 조건을 모두 만족해야 통과(PASS)입니다.

- 가져오기와 세 가지 검사 명령의 종료 코드가 모두 `0`입니다.
- 각 테스트가 `PASS`로 시작하는 요약을 출력합니다.
- 출력에 파싱 오류나 스크립트 오류가 없습니다.

Windows 렌더러 검사는 아래 명령으로 실행합니다. 실제 창에서 마우스와 키보드 입력을 주입하며 `.godot/review-1280x720`과 `.godot/review-1920x1080`에 각각 8장의 캡처를 남깁니다. 해상도, 버튼 경계, 글꼴과 입력 경로를 자동으로 확인하고 전신 잘림과 가독성은 캡처로 확인합니다.

```powershell
& $Godot --path . --windowed --resolution 1280x720 --script res://tests/test_mission.gd --quit-after 600 -- --capture
& $Godot --path . --windowed --resolution 1920x1080 --script res://tests/test_mission.gd --quit-after 600 -- --capture --1080p
```

## 임시 아트

`art/platform.jpg`는 Antigravity Nano Banana로 생성한 개발용 승강장 시안 A입니다. 인물은 Claude Code로 제작한 임시 SVG 네 점이며 최종 원화는 별도로 교체합니다. 배경이나 인물이 없어도 대체 도형으로 작전을 진행할 수 있습니다. [아트 교환 안내](docs/art-guide.md)와 [화면 기준](DESIGN.md)에 크기와 배치를 정리했습니다.
