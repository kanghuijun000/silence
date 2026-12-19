# SILENCE 외부 3D 에셋 연결

## 환경 모델 자동 준비

기존 프로젝트의 `environment-assets.js`에 CC0로 명시된 Tevy.dev GLB 모델을 새 Unity 프로젝트에서도 사용한다.

- Unity glTFast 6.21.0으로 GLB를 Unity GameObject 에셋으로 임포트한다.
- Unity Editor를 처음 열면 누락 모델 다운로드를 한 번 자동 시도한다.
- 수동 재시도 메뉴: `SILENCE → Assets → Download CC0 Environment Models`
- GitHub Actions 빌드도 `Tools/download-cc0-assets.sh`로 빌드 전에 모델을 준비한다.
- GLB 원본은 Git에서 제외된다. 다운로드나 임포트에 실패하면 절차적 대체물을 사용한다.

자동으로 받는 모델은 병원 병동/수술실, 들것, 휠체어, IV 스탠드, 의료 카트, 프라이버시 스크린, 공장 홀, CNC 장비, 산업용 로봇 팔, 증기 배관, 하수 터널, 서버실이다.

모델 파일은 `Assets/Resources/Silence/Environment/` 및 `Assets/Resources/Silence/Props/`에 저장된다. 런타임 생성기는 해당 모델을 찾으면 사용하고, 찾지 못하면 임시 모델을 만든다.

2026-12-20 KST GitHub Actions에서 13종 전체 다운로드, GLB 시그니처/파일 크기 검사, 아티팩트 업로드까지 통과했다. Unity Editor에서 실제 임포트·렌더링·배치 상태는 아직 검증하지 않았다. 원본 저장소의 환경 에셋 코드가 해당 GLB 모델을 CC0로 명시했지만, 공개 배포 전에는 각 모델 원본 페이지의 최신 라이선스와 재배포 조건을 다시 확인한다. GLB 원본을 GitHub 저장소에 재배포하지 않는다.

## 아직 필요한 괴물 모델

괴물은 아직 AI 검증용 캡슐이다. 최종 리깅 모델은 아래 경로에 연결한다.

`Assets/Resources/Silence/Characters/Monster.prefab`

검토 후보: [Creep Horror Creature](https://assetstore.unity.com/packages/3d/characters/creatures/creep-horror-creature-244853). Asset Store에서 패키지를 가져온 뒤 사용할 프리팹을 위 경로에 배치한다. 패키지의 현재 가격·라이선스·포함 애니메이션을 가져오기 전에 확인한다.

괴물 프리팹에는 Animator Controller를 연결한다. AI는 `Speed`, `MoveSpeed`, `MotionSpeed` 중 하나의 Float 파라미터가 있으면 이동 속도를 전달하고, `IsChasing` 또는 `Chasing` Bool 파라미터가 있으면 추격 상태를 전달한다. NavMeshAgent가 이동을 담당하므로 Animator의 Apply Root Motion은 끈다. 모델의 자식 Collider는 시야 판정을 방해하지 않도록 비활성화된다.

## 최종 통합 전 확인

1. Unity 6000.0.33f1에서 GLB 임포트 경고가 없는지 확인한다.
2. 병원·공장·침수층·서버실 모델의 크기, 바닥 높이, 회전 방향을 확인한다.
3. PC와 Android에서 모델 로딩, 프레임 안정성, 메모리 사용량을 확인한다.
4. 괴물 모델을 연결한 뒤 Idle/Walk/Run 애니메이션과 계단 이동을 실제 실행으로 검증한다.

에셋이 없거나 로딩에 실패해도 기존 절차적 대체물과 핵심 게임 시스템은 유지된다.
