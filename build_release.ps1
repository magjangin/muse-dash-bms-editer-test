$ErrorActionPreference = "Stop"

Write-Host "========================================================" -ForegroundColor Cyan
Write-Host " [2번: 릴리즈용] Muse Dash 1 BMS Editor 패키징 (폴더 분리형)" -ForegroundColor Cyan
Write-Host "========================================================" -ForegroundColor Cyan

$root = $PSScriptRoot
$targetDir = Join-Path $root "publish\release"
$exePath = Join-Path $targetDir "muse dash 1 bms editer 2.exe"
$csprojPath = Join-Path $root "muse dash bms editer\muse dash bms editer.csproj"

# 1. 기존 폴더 내용 정리 (-Recurse 없이 최상위 항목만 꺼내야 하위 폴더 재삭제 ItemNotFoundException 이 안 난다)
if (Test-Path $targetDir) {
    Write-Host "[정리] 기존 릴리즈 폴더 내용 정리 중..." -ForegroundColor Gray
    Get-ChildItem -LiteralPath $targetDir -Force | Remove-Item -Recurse -Force
}

# 2. 2번 릴리즈 빌드 실행 (EmbedNoteIcons=false, AssemblyName="muse dash 1 bms editer 2")
Write-Host "[빌드] 2번 릴리즈 exe (에셋 미내장 + 2번 블루 아이콘) 패키징 중..." -ForegroundColor Yellow
dotnet clean $csprojPath -c Release -v q | Out-Null
dotnet publish $csprojPath -p:PublishProfile=release
if ($LASTEXITCODE -ne 0) {
    throw "릴리즈용 exe 빌드 실패! (종료 코드: $LASTEXITCODE)"
}

# 3. 외부 note_icons 폴더 배치 ("그 폴더가 있는 exe" 구성)
$iconsSrc = Join-Path $root "muse dash bms editer\note_icons"
$iconsDst = Join-Path $targetDir "note_icons"
$copiedIcons = $false
if (Test-Path $iconsSrc) {
    $pngCount = (Get-ChildItem -LiteralPath $iconsSrc -Filter "*.png" -File).Count
    if ($pngCount -gt 0) {
        Write-Host "[에셋] note_icons 폴더 배치 중 ($pngCount 개)..." -ForegroundColor Gray
        New-Item -ItemType Directory -Path $iconsDst -Force | Out-Null
        Copy-Item -Path (Join-Path $iconsSrc "*") -Destination $iconsDst -Recurse -Force
        $copiedIcons = $true
    }
}

Write-Host "`n========================================================" -ForegroundColor Green
Write-Host " [2번: 릴리즈용] 빌드 완료!" -ForegroundColor Green
Write-Host " 실행 파일: $exePath" -ForegroundColor Green
Write-Host " 앱 아이콘: Assets\icon_release.ico (사이언 블루 + 2번 뱃지)" -ForegroundColor Green
if ($copiedIcons) {
    Write-Host " 에셋 폴더: $iconsDst (폴더 포함 버전)" -ForegroundColor Green
} else {
    Write-Host " 에셋 폴더: 로컬 note_icons 없음 (배포본만 생성됨)" -ForegroundColor Yellow
}
Write-Host "========================================================" -ForegroundColor Green
