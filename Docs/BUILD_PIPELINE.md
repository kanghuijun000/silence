# WebGL PWA / Android APK 자동 빌드 및 배포

GitHub Actions workflow: `.github/workflows/unity-build.yml`

- Unity: 6.0.33f1 / GameCI Unity Builder v4
- PC: Unity WebGL → PWA 파일 검사 → `silence-pwa-webgl` artifact
- Android: IL2CPP APK → ZIP 구조 및 ARM64/ARMv7 라이브러리 검사 → `silence-android-apk` artifact
- Unity 프로젝트 브랜치: `rebuild/unity-urp`
- 기존 `main` 브랜치는 수정하거나 병합하지 않습니다.

## GitHub Pages 배포 경로

배포 시 기존 `main` 브랜치의 Three.js 웹 게임 파일을 읽기 전용으로 가져와 Pages 최상위에 그대로 유지합니다. Unity WebGL 결과물은 별도 하위 경로에 배포합니다.

- 기존 웹 게임: `https://kanghuijun000.github.io/silence/`
- Unity WebGL PWA: `https://kanghuijun000.github.io/silence/unity/`

Unity 게임을 Pages 최상위에 직접 덮어쓰지 않습니다. 배포 패키지를 만들 때 기존 사이트의 필수 파일과 Unity PWA 산출물을 각각 검사합니다.

저장소 설정:
1. Settings → Pages → Build and deployment → Source: **GitHub Actions**
2. Settings → Environments → `github-pages` → Deployment branches and tags에서 `rebuild/unity-urp` 허용

배포 환경 보호 규칙은 유지합니다.

## 라이선스 준비

Unity 빌드에는 Unity 라이선스가 필요합니다. 라이선스 파일 내용은 채팅이나 저장소 파일에 올리지 않습니다.

1. Unity Hub에서 Unity Personal 라이선스를 활성화합니다.
2. GitHub 저장소 Settings → Secrets and variables → Actions에서 `UNITY_EMAIL`, `UNITY_PASSWORD`와 유효한 `UNITY_LICENSE` ULF 또는 `UNITY_SERIAL`을 등록합니다.
3. Actions에서 workflow를 실행합니다.

워크플로는 라이선스 원문이나 시리얼을 로그에 출력하지 않고, ULF의 DeveloperData와 시리얼 형식만 검증합니다.

## 빌드 전후 검사

Unity 빌드 전에는 다음 항목을 검사합니다.

- 시작 씬 파일이 존재하고 Build Settings에 활성화되어 있는지
- URP 에셋이 생성되고 Graphics Settings와 Quality Settings에 모두 적용됐는지
- 런타임 셰이더가 Graphics Settings의 Always Included Shaders에 포함됐는지
- Android가 IL2CPP와 ARM64/ARMv7을 사용하도록 설정됐는지
- Player 및 런타임 화면 방향이 가로 고정인지
- WebGL이 전용 PWA 템플릿과 Gzip 설정을 사용하는지
- 구형 Input Manager가 활성화되어 모바일 터치 및 키보드 입력 코드와 일치하는지

Unity 빌드 콜백은 실패를 기록하고도 빌드 도구가 성공을 표시할 수 있으므로, 검증이 끝난 경우에만 플랫폼별 marker 파일을 생성합니다. 빌드 후 marker가 없으면 산출물을 성공으로 취급하지 않습니다.

Android APK는 압축 파일 무결성, AndroidManifest, DEX, ARM64/ARMv7 IL2CPP 및 Unity 라이브러리를 검사합니다.

WebGL은 설치 manifest, 아이콘, 서비스 워커, Unity loader, 템플릿 치환 여부, Gzip 전체 스트림 무결성을 검사합니다.

## PWA 캐시 및 검증 범위

서비스 워커는 앱 셸과 설치 아이콘을 캐시합니다. Unity의 대용량 데이터·프레임워크·WASM 파일은 캐시 용량 문제를 피하기 위해 네트워크에서 불러옵니다. 따라서 오프라인 전체 실행을 보장하지 않습니다.

CI 빌드와 정적 산출물 검사가 통과해도 실제 Chrome/Edge에서의 WebGL 실행, PWA 설치, 오디오, 전체 화면 및 포커스 동작과 Android 실기기 설치·방향 고정·프레임 안정성은 별도 기기 테스트가 필요합니다. CI 성공만으로 실기기 런타임까지 검증됐다고 표시하지 않습니다.
