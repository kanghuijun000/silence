# SILENCE — Unity 재개발

이 브랜치는 기존 Three.js 웹 게임을 보존한 채 새 Unity 프로젝트를 개발하기 위한 독립 작업 공간입니다.

- 기존 기준 브랜치: `main` (수정하지 않음)
- 신규 개발 브랜치: `rebuild/unity-urp`
- 1차 목표 플랫폼: Windows PC + Android
- 렌더링: Universal Render Pipeline (URP)
- Unity 기준: Unity 6.0.33f1

## 개발 원칙

1. 층간 이동은 텔레포트가 아닌 연속된 3D 공간이어야 합니다.
2. 중앙 아트리움은 층 사이가 시각적으로 개방되어야 합니다.
3. 플레이어와 괴물은 같은 이동 가능한 경로를 사용해야 합니다.
4. 최종 괴물은 리깅된 캐릭터와 상태 기반 애니메이션을 사용합니다.
5. PC와 Android는 같은 게임 규칙과 월드를 사용하되, 입력 방식과 그래픽 품질은 기기에 맞게 조절합니다.
6. 기능은 작은 테스트 단위로 검증한 뒤 통합합니다.

## 현재 구현된 프로토타입

- Unity 런타임에서 생성되는 5층 개방형 아트리움 회색박스 맵
- 중앙 공간을 비워 위층/아래층이 보이도록 한 구조
- 경사 충돌면과 시각적 발판을 분리한 연속 계단 이동 실험
- PC 키보드/마우스 및 기본 Android 터치 이동/시점 입력
- NavMesh 기반 임시 괴물 AI: 배회, 소리 조사, 시야 추격, 마지막 목격 위치 수색
- 걷기/달리기 소리 이벤트 및 괴물 흥분도
- 5회 충전/5초 탐지/5초 재사용 대기 감지기, B3 사용 제한, 6개 시간제 충전 장치, 탐지 시 미니맵 괴물 표시
- 3초 달리기/10초 회복 스태미나와 침수층 이동 속도 페널티
- 병원 2개 층, 공장, 침수 정비층, 지하 설비층으로 구성된 5층 테마 구조
- 모바일 이동 터치 영역, 시점 터치, 달리기 토글, 현재 층 표시
- UGUI 기반 시작 화면, 반응형 HUD, 일시정지/재개, 재시작 및 게임 종료 화면
- GitHub Actions 빌드 전에 CC0 환경 모델을 자동 준비하는 스크립트
- URP 에셋 자동 생성 및 Graphics/Quality 파이프라인 설정 스크립트
- 무료 병원/괴물 에셋을 Resources 경로로 연결할 수 있는 교체 지점(에셋 미수입 시 절차적 대체물 사용)
- 시작 씬과 Windows/Android 빌드 진입점
- GitHub Actions Windows/Android 빌드 워크플로

현재 괴물은 AI 검증용 캡슐이며 최종 캐릭터가 아닙니다. 외부 리깅 모델과 병원 에셋을 연결할 Resources 경로 및 Animator 파라미터 연결부를 준비했지만, 에셋 원본은 아직 프로젝트에 수입되지 않았습니다. 현재 AI는 기본 상태 전환을 구현한 프로토타입으로, 장애물 상황별 시야 판정·계단 경로·반복 추격 안정성은 Unity 실행 테스트가 필요합니다. 외부 환경/괴물 에셋, 완성된 애니메이션, 최종 녹음·믹싱, 최종 아트 UI 및 세부 탈출 연출은 아직 남아 있습니다. 현재 UGUI는 기능 검증용 디자인입니다. 현재 사운드는 로컬 생성형 임시 효과음이며 최종 사운드 디자인이 아닙니다.

## 프로젝트 열기

Unity Hub에서 이 저장소를 내려받은 뒤 저장소 루트를 프로젝트로 엽니다. Unity 6 에디터와 Android Build Support가 필요합니다. Unity Editor에서 패키지 임포트 및 스크립트 컴파일이 끝난 뒤 `SilencePrototype` 씬을 실행합니다.

## 빌드 자동화

Windows와 Android 빌드 workflow가 추가되었습니다. 중복 실행을 막기 위해 현재는 수동 실행 방식입니다. 실제 빌드를 실행하려면 GitHub Actions secret `UNITY_LICENSE` 설정이 필요합니다. 자세한 내용은 [Docs/BUILD_PIPELINE.md](Docs/BUILD_PIPELINE.md)를 확인하세요.

## 검증 상태

GitHub 소스 파일 생성과 정적 검토는 진행 중입니다. 이전 CI 실행은 Unity 라이선스 secret이 비어 있어 빌드 단계에서 중단된 것을 로그로 확인했습니다. Unity Editor에서 실제 C# 컴파일, 씬 실행, 계단 왕복, AI 추적, Windows 실행 및 Android APK 설치 검증은 아직 통과하지 않았습니다. 테스트 결과가 확인되기 전에는 실행 성공으로 표시하지 않습니다.

설계 및 테스트 기준: [Docs/REDEVELOPMENT_PLAN.md](Docs/REDEVELOPMENT_PLAN.md)  
외부 에셋 준비 및 연결: [Docs/ASSET_INTEGRATION.md](Docs/ASSET_INTEGRATION.md)
