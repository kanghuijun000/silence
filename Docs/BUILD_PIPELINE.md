# Windows / Android 자동 빌드

GitHub Actions workflow: `.github/workflows/unity-build.yml`

- Windows: `StandaloneWindows64`
- Android: `Android` (IL2CPP, ARM64 + ARMv7, 최소 API 24)
- 결과물: Actions 실행의 Artifacts에 각각 업로드
- Unity 빌드 runner: Ubuntu 22.04 LTS
- 빌드 전 `Tools/download-cc0-assets.sh`가 GLB 환경 모델 13종을 준비하며, 실패한 모델은 절차적 대체물로 처리
- 실행: Actions 탭에서 `SILENCE Unity builds`를 수동 실행

## 라이선스 준비

Unity 빌드에는 Unity 라이선스가 필요합니다. 라이선스 파일 내용은 채팅이나 저장소 파일에 올리지 않습니다.

1. Unity Hub에서 Unity Personal 라이선스를 활성화합니다.
2. Unity 라이선스 파일을 확보합니다.
3. GitHub 저장소 Settings → Secrets and variables → Actions에서 `UNITY_LICENSE`라는 이름의 Repository secret을 만들고 파일 내용을 secret 값으로 등록합니다.
4. Actions에서 `SILENCE Unity builds`를 수동 실행합니다. 워크플로는 시작 직후 `UNITY_LICENSE`가 비어 있는지 검사하고, 없으면 빌드 전에 중단합니다.

Unity Editor에서 프로젝트를 열면 GLB 환경 모델 다운로드도 한 번 자동 시도됩니다. 실패 시 `SILENCE → Assets → Download CC0 Environment Models` 메뉴로 재시도할 수 있습니다. 다운로드한 GLB 원본은 Git에 커밋하지 않습니다.

현재 연결된 GitHub 도구에서는 저장소의 비밀 값이나 사용자의 Unity 라이선스를 읽을 수 없으므로, secret이 준비되기 전에는 실제 Windows 빌드와 APK 생성이 완료됐다고 볼 수 없습니다.
