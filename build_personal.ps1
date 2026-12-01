$ErrorActionPreference = "Stop"

Write-Host "========================================================" -ForegroundColor Cyan
Write-Host " [1번: 개인용] Muse Dash 1 BMS Editor 패키징 (내장 exe)" -ForegroundColor Cyan
Write-Host "========================================================" -ForegroundColor Cyan

$root = $PSScriptRoot
$targetDir = Join-Path $root "publish\personal"
$exePath = Join-Path $targetDir "muse dash 1 bms editer 1.exe"
$csprojPath = Join-Path $root "muse dash bms editer\muse dash bms editer.csproj"
$iconsSrc = Join-Path $root "muse dash bms editer\note_icons"

# 0. 내장용 에셋 사전 확인 (비어 있으면 개인용 창 제목·아이콘 판별까지 깨진다)
$iconFiles = if (Test-Path $iconsSrc) { Get-ChildItem -LiteralPath $iconsSrc -Filter "*.png" -File } else { @() }
if ($iconFiles.Count -eq 0) {
    throw "개인용 빌드는 'muse dash bms editer\note_icons\*.png' 가 필요합니다. 먼저 노트 그림을 준비하십시오."
}

# 1. 기존 폴더 내용 정리 (-Recurse 없이 최상위 항목을 꺼내 Remove-Item -Recurse 로 지워야 중복 삭제 크래시가 안 난다)
if (Test-Path $targetDir) {
    Write-Host "[정리] 기존 개인용 폴더 내용 정리 중..." -ForegroundColor Gray
    Get-ChildItem -LiteralPath $targetDir -Force | Remove-Item -Recurse -Force
}

# 2. 1번 개인용 빌드 실행 (EmbedNoteIcons=true, AssemblyName="muse dash 1 bms editer 1")
Write-Host "[빌드] 1번 개인용 exe (에셋 $($iconFiles.Count)개 내장 + 1번 골드 아이콘) 패키징 중..." -ForegroundColor Yellow
dotnet clean $csprojPath -c Release -v q | Out-Null
dotnet publish $csprojPath -p:PublishProfile=personal
if ($LASTEXITCODE -ne 0) {
    throw "개인용 exe 빌드 실패! (종료 코드: $LASTEXITCODE)"
}

Write-Host "`n========================================================" -ForegroundColor Green
Write-Host " [1번: 개인용] 빌드 완료!" -ForegroundColor Green
Write-Host " 실행 파일: $exePath (단독 내장 exe)" -ForegroundColor Green
Write-Host " 앱 아이콘: Assets\icon_personal.ico (골드 앰버 + 1번 뱃지)" -ForegroundColor Green
Write-Host " (Git 추적 제외: .gitignore 적용됨)" -ForegroundColor Green
Write-Host "========================================================" -ForegroundColor Green
