# UsbDeviceInfoViewer

Windows USB 장치 정보를 조회하는 데스크톱 애플리케이션입니다.

Windows SetupAPI를 통해 연결된 USB 장치를 열거하고, 각 장치의 상세 속성을 확인할 수 있습니다.

## 주요 기능

- USB 장치 스캔 및 목록 표시
- 장치별 상세 속성 조회:
  - Instance ID / Device Path
  - Description / Friendly Name
  - Manufacturer
  - Hardware IDs / Compatible IDs
  - Location / Service / Class / Class GUID
  - Driver / Enumerator Name / Physical Device Object Name
- USB Device 및 Candlelight(CAN 인터페이스) 장치 인터페이스 지원
- 중복 장치 자동 필터링

## 스크린샷

_(추후 추가 예정)_

## 요구 사항

- Windows 10 이상
- .NET 8.0

## 빌드 및 실행

```bash
dotnet build
dotnet run
```

## 기술 스택

- C# / .NET 8.0
- Windows Forms
- Windows SetupAPI (P/Invoke)

## 라이선스

MIT
