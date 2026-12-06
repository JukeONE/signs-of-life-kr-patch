# Signs of Life 한글패치 — by.김쥬크

Steam판 **Signs of Life** (Build 26575361) 한글패치입니다.

## 설치
1. [Releases](../../releases)에서 `SignsOfLife_KR_v1.09.zip`을 받아 압축을 풉니다.
2. 게임을 끈 상태에서 `SignsOfLife_KR_v1.09.exe`를 실행합니다. Steam 게임 폴더를 자동으로 찾습니다 (못 찾으면 **[폴더]**로 `Signs of Life.exe`가 있는 폴더를 고르세요).
3. **[설치]**를 누르고, 평소처럼 게임을 실행합니다.

- **[복원]**을 누르면 게임 파일이 설치 전과 똑같이 돌아갑니다.
- 바꾼 원본 파일은 `파일이름.kjbak`으로 백업되고, 게임 폴더에 설치 기록 `kimjuke_patch.txt`가 남습니다.
- 설치 파일에는 게임 원본 데이터가 들어 있지 않습니다. 정품 게임 파일에 번역과 바뀐 부분만 적용합니다.
- 서명 없는 프로그램이라 Windows 경고가 뜨면 [추가 정보] → [실행]을 누르세요.
- 필요 환경: Windows 10/11 (.NET Framework 4.x 기본 포함)

## 주의사항
- **Build 26575361용**입니다. 설치기는 파일이 이 빌드의 원본과 똑같을 때만 바꾸고, 다르면 "버전이 달라 건너뜀"으로 건너뜁니다 (게임이 깨지지 않도록).
- 게임이 업데이트되면 먼저 [복원]을 누르고, 새 빌드용 한글패치가 나오면 다시 설치하세요.
- 예전 버전 한글패치를 설치했다면 [복원]을 먼저 누른 뒤 [설치]하세요.
- 예전 한글 모드(`문서\My Games\Signs of Life\Mods\KoreanPatch`)가 있으면 이 패치 위에 예전 번역을 덮어씁니다. 게임 [모드] 메뉴에서 끄거나 그 폴더를 지워 주세요.

## 내용
- 메뉴·설정·튜토리얼·대사(AGIS 일반/로봇 말투)·아이템·옷/방어구·무기·도감·제작법·타일·상태 효과·데이터패드·일지·도움말 등 게임 문구 한글화
- 내장 콘텐츠(씨앗·음식·무기·도구·사이버네틱 등 약 300종)의 이름·설명, 제작 재료 칸 이름, NPC 이름 한글화
- 대화창 화자 이름(슈타인 박사, 래리, 빌리, 아이톤) 한글 표시
- 구조물 이름 한글화, 실행 파일 안에 직접 들어 있는 화면 문구(무기 능력치, 장비 창 효과, 통신 콘솔 메시지, 체스 말 등) 한글화
- 엘리베이터 층 표지판 그림 한글화 (함교·식당·수경재배·숙소·의무실·냉동 수면실·장비실/발전기실 + 격납고)
- 보급실 진단 모니터 글자 그림 한글화 (MEG 시스템 진단·채굴·잡기·조명·설치·완료·스캔, `Prefabs/supplyRoomDisplayCompiled.xnb` 포함)
- 슈타인 박사·래리 대사의 하게체를 자연스러운 반말로 정리
- 시작 인트로 자막 글씨 크게 (20 → 30)
- 한글 글꼴: SoL Hangul Gothic (나눔고딕 ExtraBold의 세로 기준값만 게임 글꼴에 맞춘 수정본)을 게임의 보조 글꼴 자리에 넣어, 영문·숫자는 원래 글꼴(Russo One) 그대로 두고 한글만 이 글꼴로 표시
- **캐릭터 이름 한글 입력** (게임 실행 파일과 엔진을 설치할 때 고침)
  - 이름 칸에 한글·숫자·띄어쓰기 입력 가능 (파일 이름에 못 쓰는 기호는 막음)
  - 조합 중인 글자가 이름 칸에 바로 보임
  - 조합 중 백스페이스가 앞 글자까지 지우지 않음
  - 2초 동안 입력이 없으면 글자가 자동 확정되어, 백스페이스 한 번에 한 글자씩 지워짐
- 용어: 단축바(Hotbar), 제작법(Recipe), 리스폰(Respawn), 파이오니어 기지(Pioneer Station)

## 원리
- 번역: `Content/Config`의 JSON 18개, `Content/LoadedContent/VanillaContent`의 아이템·구조물 파일, `Content/XML/RecipeData.xml`(재료 칸 이름), `Content/JSON/NPCProfiles`에서 화면에 표시되는 칸만 바꿉니다 (총 384개 파일). 설치기는 원본 파일의 MD5를 확인한 뒤, 지정한 위치에 한글 문자열만 끼워 넣습니다 (`patch/kjdata/*.kjs`, 원문 미포함).
- 표지판: `Content/SpriteSheets/prefabSpriteSheet.xnb`를 풀어 층 이름·모니터 글자 사각형만 한글 그림으로 바꾸고 비압축 XNB로 저장합니다 (`patch/kjdata/.../prefabSpriteSheet.kjimg`에는 바꾼 사각형 픽셀만 들어 있음).
- 글꼴: `Content/Fonts/NotoSans/NotoSansArmenian-Regular.ttf` 자리에 SoL Hangul Gothic (게임이 Noto 글꼴들을 대체 글꼴로 이어 쓰는 구조를 이용).
- 이름 입력: 설치기가 Mono.Cecil로 `Signs of Life.exe`(이름 글자 필터, 이름 칸 표시)와 `MonoGame.Framework.dll`(SDL 한글 조합 이벤트, 조합 중 백스페이스 무시, imm32로 자동 확정)을 고치고, 대화창 화자 이름 표시 함수(`DialogueBox.DisplaySpeakerName`)에 한글 이름을 넣고, 화면 문구가 들어 있는 메서드의 문자열을 한글로 바꿉니다(`installer/ExeStrings.cs`) (`installer/SolCode.cs`).

## 저장소 구성
- `text/` 한글 번역 표 (JSON 위치 → 한글, 내장 콘텐츠는 파일별 한글 목록. 원문은 저작권 때문에 포함하지 않음)
- `patch/` 설치 명령(`kjpatch.txt`), 번역 끼워 넣기 자료(`kjdata/*.kjs`), 한글 글꼴
- `installer/` 김쥬크 설치기 소스 (C# WinForms, 주크박스 창·패치 로직·코드 패치)
- `lib/`, `tools/`, `music/` Mono.Cecil, 빌드·API 검사 도구, 배경음 박자 자료 (배경음 곡 파일은 포함하지 않음)
- `licenses/` 글꼴 라이선스
- 빌드: `music/bgm.mp3`를 넣은 뒤 `NAME=SignsOfLife_KR_v1.09 CECIL=1 sh tools/build.sh`

## 감사
- 한글 글꼴: 나눔고딕 ExtraBold (NAVER) — SIL Open Font License 1.1. 세로 기준값(줄 높이)만 고쳐 OFL 규정대로 이름을 SoL Hangul Gothic으로 바꿔 같은 라이선스로 포함
- 엘리베이터 표지판·보급실 모니터 글자: 갈무리(Galmuri, quiple) — SIL Open Font License 1.1, 글꼴로 그린 그림만 포함
- 배경음: "Psychedelic Blues Rock Instrumental" by nickpanek ([Pixabay](https://pixabay.com/)) — Pixabay Content License, 설치기 안에만 포함
- 원작: [Signs of Life](https://store.steampowered.com/app/263200/) (Steam)
