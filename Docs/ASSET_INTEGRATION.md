# SILENCE 외부 에셋 연결 가이드

이 문서는 최종 3D 에셋을 절차적 임시 오브젝트와 교체하기 위한 기준이다.

## 현재 연결 방식

게임은 에셋이 아직 없는 상태에서도 실행을 시도할 수 있도록 절차적 대체물을 유지한다. 실제 에셋을 가져오면 아래 경로에 프리팹을 배치해 런타임 생성기가 자동으로 사용하게 한다.

| 용도 | Resources 경로 |
|---|---|
| 병원 침대 | `Assets/Resources/Silence/Props/HospitalBed.prefab` |
| 괴물 캐릭터 | `Assets/Resources/Silence/Characters/Monster.prefab` |

에셋 프리팹은 원점이 발바닥에 오도록 피벗과 크기를 확인한다. 괴물은 NavMeshAgent가 붙은 AI 루트의 자식으로 생성되며, 모델의 자식 Collider는 시야 판정을 방해하지 않도록 비활성화된다.

## 검토한 무료 후보

아래 후보는 Unity Asset Store에서 무료로 표시되고, 페이지에 표기된 라이선스가 Standard Unity Asset Store EULA인 항목이다. 저장소에는 에셋 원본을 재배포하지 않는다. 실제 사용 전에는 각 상품 페이지의 최신 조건과 패키지 내용을 다시 확인한다.

- [PBR - Hospital Horror Pack. Free](https://assetstore.unity.com/packages/3d/environments/pbr-hospital-horror-pack-free-80117)
  - 무료 표시, 165.6 MB, 버전 1.2
  - Unity 6000.0.33 기반, 병원 구조물·침대·의료 소품 포함
  - Standard Unity Asset Store EULA
- [Creep Horror Creature](https://assetstore.unity.com/packages/3d/characters/creatures/creep-horror-creature-244853)
  - 무료 표시, 216.9 MB, 버전 1.0
  - 리깅된 괴물 모델과 애니메이션 포함, URP 호환 표기
  - Standard Unity Asset Store EULA

두 패키지는 저장소에 포함되거나 자동 다운로드된 상태가 아니다. Unity Asset Store 계정에서 직접 라이선스를 확보하고 패키지를 가져와야 한다. 에셋 원본 파일을 GitHub에 무단 재배포하지 않는다.

## 가져온 뒤 연결

1. Unity Hub에서 Unity 6000.0.33f1을 사용한다.
2. Unity Editor의 Package Manager에서 My Assets를 열고 위 패키지를 다운로드·가져온다.
3. 병원 패키지에서 침대 프리팹 하나를 골라 `Assets/Resources/Silence/Props/HospitalBed.prefab`로 복사한다.
4. 괴물 패키지에서 사용할 프리팹을 골라 `Assets/Resources/Silence/Characters/Monster.prefab`로 복사한다.
5. 괴물 프리팹에 Animator Controller가 연결되어 있는지 확인한다. NavMeshAgent가 이동을 제어하므로 Animator의 Apply Root Motion은 끈다.
6. 애니메이터 컨트롤러에 `Speed` 또는 `MoveSpeed` 또는 `MotionSpeed`라는 Float 파라미터가 있으면 AI가 이동 속도를 전달한다. `IsChasing` 또는 `Chasing` Bool 파라미터가 있으면 추격 상태도 전달한다.
7. PC와 Android 양쪽에서 모델 크기, 발 위치, 회전 방향, 애니메이션, 프레임 성능을 확인한다.

## 주의

- 무료 에셋이라고 해서 원본 파일을 게임과 함께 공개 저장소에 재배포할 수 있다는 뜻은 아니다.
- 이 후보는 최종 채택 확정이 아니라 호환성·라이선스를 확인한 시작점이다. 실제 모델의 스타일이 게임 분위기와 맞는지, 모바일 성능에 적합한지는 Unity에서 직접 확인해야 한다.
- 외부 패키지 수입 전에는 임시 절차적 환경과 캡슐 괴물이 계속 대체물로 남는다.
