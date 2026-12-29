# RE:ORDER 첫 작전 · Unity

Unity Hub의 **Projects**에서 이 문서가 있는 `Unity` 폴더를 추가하고 Windows용 **6000.7.1f1**로 여세요. 첫 실행에서 Unity가 패키지를 가져올 때는 네트워크 연결이 필요할 수 있습니다.

1. Project 창에서 `Assets/Reorder/Scenes/FirstOperation.unity`를 더블클릭합니다.
2. **Play**를 누른 다음 Game 탭을 클릭합니다. 해상도는 1280×720 또는 1920×1080을 권장합니다.
3. 숫자 1~3으로 명령을 선택하고 예상 순서를 확인합니다. Esc로 취소하고 Enter로 확정합니다. 화면의 버튼으로도 같은 조작을 할 수 있습니다.
4. 결과 화면에서 R 또는 **재도전**을 누릅니다. 플레이를 마칠 때는 에디터 상단의 Stop을 누르세요.

게임 자체는 로컬에서 실행됩니다. 에디터 자동화를 사용할 때는 `com.unity.pipeline` 1.2.0과 연결할 프로젝트의 절대 경로를 확인하세요. 테스트 중에는 다른 프로젝트가 아닌 `FirstOperation` 장면을 열어 둡니다.

## 동작 확인

새로 Play를 시작하고 명령을 고르기 전에 에디터 메뉴에서 **REORDER → Check first operation**을 한 번 실행합니다. 검사가 끝날 때까지 Game 탭에 입력하지 마세요. 실제 입력 대기열로 마우스 드래그 취소, 명령 선택, Esc, 확정, 제압 잠금, 구조와 폐쇄, 재도전을 검사합니다. 성공하면 Console에 `PASS REORDER Play checks`가 표시됩니다.

일반 작전의 8개 경로와 선택 상태, 재시작 전 입력 무효화는 에디터를 열지 않고도 검사할 수 있습니다. 저장소 루트에서 Windows PowerShell로 다음 명령을 실행하세요.

```powershell
.\Unity\Tests\Test-Mission.ps1
```

사용자 폴더에 설치된 Unity CLI가 없으면 `-EditorPath`에 해당 버전의 `Editor\Unity.exe` 전체 경로를 지정하세요. 스크립트는 에디터에 포함된 Mono와 C# 컴파일러를 사용합니다.

## 파일 구성

- `Mission.cs`가 순서, 명령 타당성, 미리보기와 결과를 관리합니다. `MissionView.cs`는 입력과 화면을 담당합니다.
- `Ink.cs`는 화면 비율과 한글 글꼴을 처리하고 `Station.cs`는 인물과 격리문을 그립니다. Windows에서는 맑은 고딕을 우선합니다.
- `Assets/Reorder/Resources/Reorder`에 기존 배경 및 인물 리소스가 있습니다. 인물은 저장소의 `art/standins` SVG를 Godot 4.5.1에서 두 배 크기인 640×960 PNG로 렌더했습니다. 교체 시 파일명과 발 위치를 유지합니다.
- `FirstOperation`은 빌드 목록의 첫 장면입니다. 현재 검증 범위는 Windows 에디터의 일반 작전입니다. 지연 저항과 독립 실행 파일은 포함하지 않습니다.
