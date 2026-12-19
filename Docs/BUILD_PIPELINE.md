# WebGL PWA / Android APK 자동 빌드

GitHub Actions workflow: `.github/workflows/unity-build.yml`

- PC: Unity WebGL 빌드 → `silence-pwa-webgl` artifact
- Android: IL2CPP APK용 빌드 → `silence-android-apk` artifact
- Unity: 6.0.33f1 / GameCI Unity Builder v4
- 실행: Actions 탭에서 `SILENCE Unity builds` 수동 실행
- PWA 템플릿: `Assets/WebGLTemplates/SilencePWA`
- 게임 내 그래픽 프리셋: 고화질 / 기본 / 저화질·성능 최적화

## 라이선스 준비

Unity 빌드에는 Unity 라이선스가 필요합니다. 라이선스 파일 내용은 채팅이나 저장소 파일에 올리지 않습니다.

1. Unity Hub에서 Unity Personal 라이선스를 활성화합니다.
2. GitHub 저장소 Settings → Secrets and variables → Actions에서 `UNITY_LICENSE` Repository secret을 등록합니다.
3. Actions에서 workflow를 실행합니다.

## 빌드와 배포의 차이

현재 workflow는 두 플랫폼의 빌드 산출물을 Actions artifact로 생성합니다. WebGL artifact가 생성되는 것만으로 공개 웹사이트에 자동 배포되지는 않습니다. GitHub Pages의 현재 배포 설정과 기존 사이트 경로를 확인한 뒤, 기존 `main` 및 기존 사이트를 덮어쓰지 않는 별도 경로로 배포를 연결해야 합니다.

## PWA 캐시 주의

첫 실행에는 Unity WebGL 데이터 파일을 내려받아야 하므로 네이티브 APK보다 초기 로딩이 길 수 있습니다. 서비스 워커는 동일 출처의 성공한 GET 응답을 캐시하지만, 실제 브라우저 저장공간 한도와 대용량 파일 캐시 동작은 브라우저 테스트가 필요합니다. 오프라인 실행이 보장됐다고 간주하지 않습니다.

## 검증 제한

이 저장소의 Unity 빌드는 `UNITY_LICENSE` secret이 있어야 시작할 수 있습니다. 빌드 성공 후에도 PC Chrome/Edge 실행, PWA 설치, 오디오 시작, 전체 화면/포커스, Android 실제 기기 설치와 프레임 안정성을 별도로 확인해야 합니다.
