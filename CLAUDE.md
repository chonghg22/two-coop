# CLAUDE.md

이 파일은 이 저장소에서 작업하는 Claude Code를 위한 안내다.
**설계 근거·의사결정의 원본은 `AGENTS.md`다. 작업 시작 전 반드시 `AGENTS.md`를 읽는다.**
CLAUDE.md는 그 결정들을 코딩 작업에 적용하기 위한 요약·규칙만 담는다. 충돌 시 `AGENTS.md`가 우선한다.

## 프로젝트 한 줄
물리 기반 협동 조종 레이지 게임. 두 플레이어가 하나의 물리 탈것(굴러가는 공 + 널빤지)에
함께 타고 각자 좌/우 입력 하나씩만 담당한다. Unity 6 / C# / 3D. 뒤에서 보는 고정 카메라.

## 스택
- 엔진: Unity 6 (6000.3.18f1) / C# / 개발 환경 macOS
- 렌더: **Built-in 파이프라인**. URP/HDRP 도입 금지
- 물리: **3D (Physics / Rigidbody)**. `Physics2D` 계열 API 사용 전면 금지
- 대상: Windows + macOS, 영/한
- 저장소: chonghg22/paddle-coop

## 반드시 지킬 아키텍처 제약 (위반 시 리뷰에서 반려)
- **부트스트랩 전용 씬 + 런타임 생성.** 콘텐츠를 씬에 굽지 않는다.
  모든 런타임 오브젝트는 `GameBootstrap`(유일한 composition root)에서 코드로 생성한다.
  씬 드리프트 방지가 목적이다.
- **`Physics2D` / 2D 컴포넌트 금지.** 3D 프로젝트다 (ADR-003).
- **조인트 0개.** 물리 조인트보다 명시적 상태 + PD 힘을 선호한다.
- **공 리지드바디는 `freezeRotation = true`.** 공의 시각적 회전은 속도 벡터에서 유도해
  메시에만 적용하고 물리에 되먹이지 않는다.
- **널빤지·플레이어는 물리 바디가 아니다.** 널빤지는 진행축(+Z) 롤 각 float 1개 + PD 구동,
  플레이어는 널빤지 위 위치 오프셋 2개로 취급하고 `AddForceAtPosition`으로 공에 전달한다.
- **입력은 회피용 조향이다(추진·감속 아님).** 좌/우 축으로 무게중심을 옮겨 조향해 장애물을 피한다.
  플레이어에게 속도 권한 없음 — 속도는 경사각 + drag 종단속도가 단독 결정 (ADR-003 2판, 캐빙 폐기).
- **장애물은 트리거.** 공 물리에 관여하지 않고 널빤지 롤 각속도에만 임펄스 주입.
  **장애물 접촉은 즉사가 아니라 전복 유발** — 실패는 "부딪힌 것"이 아니라 "못 버틴 것" (ADR-003 3판).
  롤 임펄스 크기 / PD 게인이 게임의 핵심 손잡이(관대함 ↔ 즉사)다.

## 디렉터리
- `Assets/Scripts/Runtime/Boot/GameBootstrap.cs` — 유일한 composition root
- `Assets/Scripts/Runtime/Prototype/DownhillPrototype.cs` — T-003 프로토타입 대상
- `Assets/Scenes/Bootstrap.unity` — GameBootstrap 하나만 있는 부트스트랩 씬
- `Assets/Tests/PlayMode/` — PlayMode 테스트 (`MetricLog`, `PhysicsBaselineTests`, `LayerContractTests`)
- `scripts/run-playmode-tests.sh` — 배치모드 PlayMode 테스트 러너
- `AGENTS.md` — 원페이저 + ADR (설계 원본)
- `docs/adr/` — ADR 문서 위치

## 테스트 실행
```bash
./scripts/run-playmode-tests.sh
```
- Unity 에디터가 열려 있으면 lockfile 때문에 실패한다. 에디터를 닫고 실행한다.
- `UNITY_PATH` 환경변수로 에디터 경로 override 가능 (기본: `/Applications/Unity/Hub/Editor/6000.3.18f1/...`).
- 결과 XML은 `TestResults/playmode-results.xml`. exit code 0=통과, 2=실패, 3=실행 실패.
- 메트릭은 로그의 `[METRIC]` 라인으로 수집된다.
- 재미 판정(ADR-003 검증 게이트)은 헤드리스 불가 — 수동 플레이테스트로만 한다.

## 스코프 감각 (scope creep 경계)
- 소형 인디. 콘텐츠 물량이 아니라 조작감 튜닝 승부. MVP 코스 1~2개 하드 캡.
- **3D라는 이유로 URP/포스트프로세싱/셰이더그래프를 도입하지 않는다.** scope creep이다.
- 절차적 애니메이션, 다수 레벨, 캐릭터 커스터마이즈, 스토리, 도전과제/리더보드는 MVP 밖.
- 별도 프로젝트 'Rope Coop'과 섞지 않는다.

## 현재 상태
- 완료: T-001 세팅, T-002a~e 설정 계약·PlayMode 하네스 3D 포팅, **T-003a 낙하 프로토타입**
  (DownhillPrototype, 확정 튜닝값 산출, 원근 카메라 정의 — commit cec6546)
- 다음: **T-003b 널빤지 상태(롤 각 float) + 조향 + 장애물 롤 임펄스**
  → T-003c 입력·실패조건 → 재미 검증(게이트) → T-004 갭/점프대
- 열린 리스크: 단일 축 의존(회피가 재미없으면 대안 축 없음) — T-003c 재미 검증에 리스크 집중.
  롤 임펄스 크기 / PD 게인 미정 (T-003b 산출물).

## 소통
- 모든 설명·질문·커뮤니케이션은 **한국어**로. 기술 용어·코드 식별자는 원문 유지.
