# 🐾 SmartPet Care (SmartDog Project)

> **TwinCAT PLC와 Supabase 클라우드, WPF를 연계한 스마트 반려동물 원격 헬스케어 및 환경 제어 시스템**

본 프로젝트는 IoT 반려견 스마트 목줄 센서 데이터를 PLC를 통해 수집하고, Supabase 클라우드 데이터베이스와 연동하여 보호자 및 관리자에게 실시간 상태 모니터링, 통계 시각화, 그리고 하드웨어(히터, 에어컨, 사료 급식기) 원격 제어 기능을 제공하는 프리미엄 스마트 펫 케어 솔루션입니다.

---

## 🏗️ 시스템 아키텍처 (Architecture)

```mermaid
graph LR
    A[Smart Collar Sensors] -->|Sensor Telemetry| B[TwinCAT PLC]
    B -->|ADS Protocol| C[SmartDogData Console]
    C -->|Real-time Data Push| D[Supabase Cloud Database]
    C -->|WebSockets| E[SmartDogSystem WPF Client]
    D -->|REST API & Auth| E
    E -->|Remote Controls| D
    D -->|Real-time Trigger| B
```

1. **하드웨어 수집 (TwinCAT PLC)**: 목줄의 온/습도 센서, 착용 감지 스트랩(`fiber_active`), 근접 센서(`proximity_active`) 상태 수집
2. **데이터 파이프라인 (SmartDogData)**: PLC 데이터를 ADS 통신으로 조회하여 Supabase 클라우드 DB에 적재 및 웹소켓 브로드캐스팅
3. **사용자 대시보드 (SmartDogSystem)**: 보호자와 관리자 화면을 분리하여 실시간 상태 확인, 과거 통계 확인(LiveCharts), 디바이스 매핑, 제어 설정 수행

---

## 🌟 주요 기능 (Key Features)

### 👨‍👩‍👧 보호자 화면 (Guardian Monitor Dashboard)
- **다중 반려동물 및 기기 매핑**: 한 명의 보호자가 여러 마리의 반려동물을 등록하고 기기 시리얼과 페어링하여 스위칭 관리 가능 (`AddPetWindow`, `ManageDeviceWindow`)
- **실시간 바이탈 텔레메트리**: 실시간 온도, 습도 모니터링 및 세션별 평균값, 누적 로그 데이터 제공
- **프리미엄 기기 상태 수치**: 스마트 칼라의 배터리 잔량(%) 및 무선 신호 감도(RSSI) 실시간 난수 연동 시뮬레이션 시각화
- **실시간 통계 및 차트**: SkiaSharp 기반 `LiveCharts`를 활용해 요약 통계와 과거 이력 추이 그래프를 입체적으로 제공 (`HistoryChartWindow`)
- **원격 환경 제어**: 에어컨 작동, 히터 작동, 사료 공급 등 물리 액추에이터 원격 제어

### 👮 어드민 제어 (Administrator Dashboard)
- **가입 및 어드민 대기자 승인**: 신규 가입 유저의 정보 및 어드민 승인 요청 리스트 확인 및 처리
- **원격 경고 임계값 설정**: 실시간으로 펫 케어 경고를 발생시킬 한계 수치(고온/저온 임계온도, 진동 임계치, 목줄 가해 압박 상한 Pa)를 데이터베이스에 즉시 동적 설정 (`AdminSettingsWindow`)

---

## 🛠️ 기술 스택 (Tech Stack)

### Client & Service
- **Language & Framework**: C#, .NET WPF (.NET 8.0 이상)
- **Database / Backend**: Supabase (PostgreSQL, Realtime, Storage)
- **Data Visualization**: LiveChartsCore.SkiaSharpView.WPF (SkiaSharp 기반 차트)
- **JSON Serialization**: System.Text.Json

### Data Collector & PLC
- **Collector App**: C# Console Application (`SmartDogData`)
- **Communication Protocol**: TwinCAT ADS (Beckhoff)
- **PLC Platform**: TwinCAT 3 (Structured Text)

---

## 📂 폴더 구조 (Folder Directory)

```directory
SmartDogProject/
├── SmartDogData/                 # PLC 데이터 수집 및 송신 콘솔 프로그램
│   ├── Program.cs
│   └── SmartDogData.csproj
├── SmartDogSystem/               # 보호자 및 어드민용 WPF GUI 클라이언트 애플리케이션
│   ├── Views/                    # 화면 레이아웃 (Windows, Pages)
│   ├── Models/                   # Supabase 데이터 및 통신 모델
│   ├── SupabaseService.cs        # Supabase API 통신 서비스 클래스
│   ├── App.xaml
│   └── SmartDogSystem.csproj
├── TwinCAT_PLC_Examples-1/       # TwinCAT PLC 백업 소스코드 및 모듈 설정 파일
│   ├── Kopo_TwinCAT_PLC_Examples.sln
│   └── ...
├── PATCHNOTES.md                 # 버전별 개발 진행 이력 (v1.0.0 ~ v6.0.0)
├── README.md                     # 본 시스템 명세 설명서
└── .gitignore                    # C# 빌드 임시 폴더 차단 설정
```

---

## 🚀 시작 가이드 (Getting Started)

### 1. 데이터베이스 설정 (Supabase Setup)
프로젝트 구동을 위해서는 Supabase 프로젝트 내에 회원 정보, 반려동물 정보, 원격 설정 테이블이 생성되어 있어야 합니다.
(이전 `v2` 버전에 포함되었던 `setup_database.sql`을 참조하여 테이블 구조를 빌드하세요.)

### 2. 프로젝트 환경 설정
WPF 앱(`SmartDogSystem`)과 데이터 수집기(`SmartDogData`) 내부의 Supabase API URL 및 API Key 정보를 설정해야 합니다.
`SupabaseService.cs` 내부의 프로젝트 연결 변수를 수정하세요:
```csharp
private static readonly string SupabaseUrl = "YOUR_SUPABASE_PROJECT_URL";
private static readonly string SupabaseKey = "YOUR_SUPABASE_ANON_KEY";
```

### 3. 빌드 및 실행
1. Visual Studio에서 `SmartDogSystem.sln` 솔루션을 엽니다.
2. 수집기(`SmartDogData`)와 모니터 앱(`SmartDogSystem`)을 각각 시작 프로젝트로 빌드 및 실행합니다.
3. TwinCAT PLC 런타임이 동작 중인 경우 실시간 데이터를 ADS 통신으로 가져와 대시보드 화면에 연동됩니다.

---

## 📝 라이선스 및 패치 이력
자세한 개발 변천사 및 상세 기능 변화는 동봉된 [패치 노트(PATCHNOTES.md)](PATCHNOTES.md) 파일을 확인하시기 바랍니다.
