# Windows / Android 자동 빌드

GitHub Actions workflow: `.github/workflows/unity-build.yml`

- Windows: `StandaloneWindows64`
- Android: `Android`
- 결과물: Actions 실행의 Artifacts에 각각 업로드
- 실행: 브랜치에 push하거나 Actions 탭에서 수동 실행

## 라이선스 준비

Unity 빌드에는 Unity 라이선스가 필요합니다. 라이선스 파일 내용은 채팅이나 저장소 파일에 올리지 않습니다.

1. Unity Hub에서 Unity Personal 라이선스를 활성화합니다.
2. Unity 라이선스 파일을 확보합니다.
3. GitHub 저장소 Settings → Secrets and variables → Actions에서 `UNITY_LICENSE`라는 이름의 Repository secret을 만들고 파일 내용을 secret 값으로 등록합니다.
4. Actions에서 `SILENCE Unity builds`를 실행합니다.

현재 연결된 GitHub 도구에서는 저장소의 비밀 값이나 사용자의 Unity 라이선스를 읽을 수 없으므로, secret이 준비되기 전에는 실제 Windows 빌드와 APK 생성이 완료됐다고 볼 수 없습니다.
