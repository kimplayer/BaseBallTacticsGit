# Scene에서 직접 편집하기 (v0.6)

## 화면 열기

1. Play를 끕니다. Play 중 수정은 종료할 때 되돌아갑니다.
2. `Assets/Dugout/Scenes/DugoutHeroes.unity`를 엽니다. 메뉴 `Dugout → Open Editable Canvas Scene`으로도 열 수 있습니다.
3. Hierarchy의 `Dugout Canvas`를 선택합니다.
4. Inspector 맨 위의 `홈 / 선수단 / 학교 대결 / 시즌 일정 / 학교 성장 / 전투 화면 편집` 버튼을 누릅니다. 선택한 화면을 켜고 Scene 카메라를 맞춥니다. 팝업은 `팝업 창 편집`을 누릅니다.
5. `Dugout Canvas/Pages` 아래의 버튼, Text, Image를 선택해 수정하고 Ctrl+S로 저장합니다.

씬 파일에는 6개 페이지, 기본 버튼 75개, 전투 칸 12개, 편성 칸 8개, 팝업이 이미 배치되어 있습니다. 모든 페이지가 한꺼번에 켜지는 것은 아닙니다. 꺼진 페이지도 Hierarchy에 남아 있으며 위 미리보기 버튼으로 전환할 수 있습니다. 메뉴는 기존 프리팹을 다시 생성하지 않습니다.

화면은 Screen Space Overlay Canvas입니다. 3D 원점의 카메라 위치와 별도로 놓이므로, Scene에서 안 보이면 `Dugout Canvas`를 선택한 뒤 Inspector 미리보기 버튼을 사용하세요. Game 탭과 Scene 탭은 별개입니다.

## 어디를 수정하나요?

| 수정할 것 | 위치 |
| --- | --- |
| 사이드 메뉴와 상단 자원 표시의 위치·색상 | `Dugout Canvas/Sidebar`, `Topbar` |
| 화면별 배치·제목·버튼 | `Dugout Canvas/Pages/<화면>` |
| 전투 배경·잔디·내야·베이스 | `Pages/Battle/BattleField (editable Images)` |
| 전투 칸 위치 | `BattleField (editable Images)/Slots` |
| 선수 카드 디자인 | `Assets/Dugout/Prefabs/Canvas/PlayerCard.prefab` |
| 선택 창·일반 카드 | 같은 폴더의 `ActionCard.prefab` |
| 명령 순서 카드·적 행동 예고 | `OrderCard.prefab`, `InfoCard.prefab` |
| 칸 내부 글자·HP 막대·팀 색상 | `FriendlySlot.prefab`, `EnemySlot.prefab` |
| 팝업 창 크기·닫기·확정 버튼 | `Dugout Canvas/Modal/Dialog` |
| 기본 화면 전체의 공통 디자인 | `DugoutCanvas.prefab` (Prefab Mode) |

Scene의 프리팹 인스턴스만 바꾸면 해당 씬의 Override가 됩니다. 모든 인스턴스를 바꾸려면 원본 프리팹을 열어 수정하세요. 필요할 때만 Inspector의 Overrides/Apply를 사용하세요.

반복 목록은 Vertical Layout Group이 정렬합니다. 카드 높이는 프리팹의 Layout Element `Preferred Height`, 카드 간격은 목록 Items의 `Spacing`으로 조절합니다. 목록 카드의 위치를 직접 이동해도 Layout Group이 정렬하는 것은 정상입니다. 개별 카드 내부 요소의 배치는 직접 편집할 수 있습니다.

## 실행할 때 유지되는 것

코드는 기존 오브젝트를 재사용하고 선수·자원·경기 내용만 갱신합니다. RectTransform, Image 색상, 폰트 크기, 고정 제목은 갱신 코드에서 덮어쓰지 않습니다. 직접 추가한 장식도 삭제하지 않습니다.

- `(editable)` 제목과 고정 버튼 문구: 직접 바꾼 내용 유지.
- `(dynamic)` 및 선수 이름, HP, 자원, 기술 버튼 문구: 저장 데이터와 게임 상태에서 채워짐. 모양은 편집 가능하나 예시 문구는 실제 내용으로 교체됨.
- 활성 페이지·선택 강조·버튼 사용 가능 여부: 게임 상태가 제어.
- 목록 샘플: 편집용 예시. 저장된 실제 선수 목록이 아니며 플레이어 저장 파일을 변경하지 않음.

`Canvas App`의 Pages, Battle View, Modal 등 참조와 `Canvas Command`의 Owner/Button 연결은 지우지 마세요. 고정 버튼의 On Click에는 Canvas Command.Invoke가 연결되어 있습니다. 편성·기술·카드 버튼의 실제 대상은 런타임 데이터에 맞춰 연결됩니다.

## Inspector에서 게임 수치 변경

`Assets/Dugout/Resources/DugoutBalance.asset`:

- 개인/전문/합동 훈련 비용, 재료, 성장량, 경험치, 컨디션 소모.
- 스카우트 비용과 휴식 회복량.
- 기본 공격 계수, 방어·호수비의 보호량.
- 기술별 AP 비용, 피해 계수, 명중 보정. Skill ID는 중복하지 마세요. 기본 공격·이동·방어·교체·대기는 AP 0 고정입니다.

`Assets/Dugout/Resources/SchoolCatalog.asset`:

- 학교 이름·스타일·초기 수준·전술 안내는 **새 캠페인을 만들 때** 적용됩니다. 기존 저장의 학교와 선수는 덮어쓰지 않습니다.
- 경기 HP/공격/수비 배율은 **새로 시작하는 경기**의 상대 복사본에 적용됩니다. 이미 진행 중인 경기와 학교 원본 능력치는 유지됩니다.
- `fortress`, `slugger`, `relay` ID는 저장 연결 키입니다. 변경하지 마세요. 새 학교 추가나 일정 변경은 별도 코드 작업이 필요합니다.

기존 세이브를 초기화할 필요 없이 비용·계수 조정은 적용됩니다. 다만 AP/피해 규칙은 진행 중 전투에도 영향을 줄 수 있으므로 경기를 마치고 Play를 끈 뒤 수정하는 것을 권장합니다. 씬의 Canvas App이 참조하는 밸런스/학교 에셋이 실제 사용됩니다.

새 기술의 행동 방식·사거리, 새 이벤트 조건, 졸업 조건, 주간 일정 등 모든 규칙을 Inspector로 옮긴 것은 아닙니다. 이 부분은 `Assets/Dugout/Scripts/Core`에서 관리합니다.

## 보존된 이전 화면과 폰트

이전 코드 기반 UI는 `Assets/Dugout/Scenes/Archive/DugoutHeroes-CodeUI.unity`에 보관했습니다. 현재 게임 씬의 기존 DugoutHeroes 오브젝트는 비활성화되어 있습니다. 동시에 켜면 두 UI가 겹칠 수 있습니다.

새 Canvas는 프로젝트에 포함된 나눔고딕을 사용합니다. 다른 PC에 맑은 고딕이 없어도 동작하며, 개별 Text에 다른 폰트 에셋을 지정해도 유지합니다. 출처: [Google Fonts / Nanum Gothic](https://github.com/google/fonts/tree/main/ofl/nanumgothic). 원본 폰트를 수정하지 않았으며 SIL OFL 1.1 저작권·라이선스는 `Assets/Dugout/Fonts/OFL.txt` 및 빌드에 포함되는 `StreamingAssets/ThirdPartyNotices/NanumGothic-OFL.txt`에 있습니다.
