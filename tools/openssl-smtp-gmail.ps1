# Gui email qua Gmail bang mot phien openssl s_client (STARTTLS, cong 587).
# Cach chay (PowerShell):  powershell -ExecutionPolicy Bypass -File "D:\lap trinh mang can ban\openssl-smtp-gmail.ps1"
# App Password duoc nhap an, khong hien tren man hinh; dong AUTH PLAIN duoc che khi in ra.

$ErrorActionPreference = 'Stop'
$openssl = 'C:\Program Files\Git\mingw64\bin\openssl.exe'
if (-not (Test-Path $openssl)) { throw "Khong tim thay openssl tai $openssl" }

$from = (Read-Host 'Gmail gui').Trim()
$to   = (Read-Host 'Email nguoi nhan').Trim()
$sec  = Read-Host 'App Password (nhap an)' -AsSecureString
$bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($sec)
try {
    $pass = ([Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)) -replace '\s', ''
} finally {
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
}
$authB64 = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes("`0$from`0$pass"))
$pass = $null
Clear-Host

$psi = New-Object Diagnostics.ProcessStartInfo
$psi.FileName = $openssl
$psi.Arguments = 's_client -starttls smtp -connect smtp.gmail.com:587 -crlf -ign_eof -debug'
$psi.UseShellExecute = $false
$psi.RedirectStandardInput = $true
$psi.RedirectStandardOutput = $true
$psi.RedirectStandardError = $true
# .NET Framework tao stdin theo Console.InputEncoding va ghi BOM ngay khi khoi dong:
# doi tam sang UTF-8 khong BOM de lenh dau tien (EHLO) khong bi Gmail tra 502.
$oldInputEncoding = [Console]::InputEncoding
try { [Console]::InputEncoding = New-Object Text.UTF8Encoding($false) } catch { }
try {
    $proc = [Diagnostics.Process]::Start($psi)
} finally {
    try { [Console]::InputEncoding = $oldInputEncoding } catch { }
}
# Ghi stdin bang UTF-8 khong BOM (BOM truoc lenh dau tien lam Gmail tra 502).
$stdin = New-Object IO.StreamWriter($proc.StandardInput.BaseStream, (New-Object Text.UTF8Encoding($false)))
$stdin.NewLine = "`n"
$stdin.AutoFlush = $true

Write-Host "> openssl $($psi.Arguments)" -ForegroundColor Cyan

$script:pending = $null
$script:tls = $false
$script:sent = $false

# Luu output goc cua openssl de xem lai khi loi (sau TLS chi la du lieu da ma hoa).
$rawLogPath = Join-Path $env:TEMP 'openssl-smtp-raw.log'
$rawLog = New-Object IO.StreamWriter($rawLogPath, $false)
$rawLog.AutoFlush = $true

# Doc va in output cho den khi gap dong thoa $until (hoac het thoi gian).
function Read-Until([scriptblock]$until, [int]$timeoutSec = 20) {
    $deadline = (Get-Date).AddSeconds($timeoutSec)
    while ((Get-Date) -lt $deadline) {
        if (-not $script:pending) { $script:pending = $proc.StandardOutput.ReadLineAsync() }
        if (-not $script:pending.Wait(200)) { continue }
        $line = $script:pending.Result
        $script:pending = $null
        if ($null -eq $line) {
            Write-Host 'openssl da dong ket noi.' -ForegroundColor Red
            return $null
        }
        $rawLog.WriteLine($line)

        if (-not $script:tls) {
            # Truoc TLS: in nguyen log -debug (thay EHLO, STARTTLS, 220 Ready to start TLS).
            Write-Host $line
            if ($line -match 'to start TLS') { $script:tls = $true }
            continue
        }

        # Sau TLS: chi in phan hoi SMTP, bo cac dong hex da ma hoa.
        # openssl -debug hay in phan hoi dinh vao mot dong hex, nen tach phan "250 ..." ra.
        $reply = $null
        if ($line -match '([2-5]\d\d[ -][245]\.\d{1,3}\.\d{1,3}\b.*)$') {
            # Dang co ma trang thai mo rong (vd "250 2.0.0 OK"): rat dac trung, tim o bat ky dau.
            $reply = $Matches[1]
        } elseif ($line -match '(?<![\d(])([2-5]\d\d[ -](?!bytes\b|bits?\b)[A-Za-z0-9].*)$') {
            $reply = $Matches[1]
        }
        if (-not $script:sent) {
            # Chua gui lenh nao: chi cho openssl bat tay TLS xong ("Verify return code").
            if (& $until $line) { return $line }
            continue
        }
        if (-not $reply) { continue }

        $line = $reply
        Write-Host $line
        if (& $until $line) { return $line }
    }
    return $null
}

function Send-Line([string]$text, [string]$shown = $text) {
    Write-Host "> $shown" -ForegroundColor Yellow
    $script:sent = $true
    $stdin.WriteLine($text)
    Start-Sleep -Milliseconds 200
}

function Send-Command([string]$text, [string]$expect, [string]$shown = $text, [int]$timeoutSec = 20) {
    Send-Line $text $shown
    $reply = Read-Until { param($l) $l -match '^\d{3} ' } $timeoutSec
    if (-not $reply -or $reply -notmatch "^$expect") {
        Write-Host "Loi: server tra ve '$reply' (mong doi $expect)." -ForegroundColor Red
        if (-not $reply) {
            Write-Host 'Khong nhan duoc phan hoi tu server (het thoi gian cho).' -ForegroundColor Red
        }
        if ($reply -match '^535') {
            Write-Host 'Sai Gmail hoac App Password. Kiem tra lai roi chay lai script.' -ForegroundColor Red
        }
        if (-not $proc.HasExited) { $proc.Kill() }
        exit 1
    }
}

try {
    # Ket noi, EHLO + STARTTLS (openssl tu gui), bat tay TLS.
    $null = Read-Until { param($l) $l -match 'Verify return code' } 30
    if (-not $script:tls) { throw 'Khong thiet lap duoc STARTTLS.' }
    Start-Sleep -Milliseconds 500

    Send-Command 'EHLO localhost' '250'
    Send-Command "AUTH PLAIN $authB64" '235' 'AUTH PLAIN ********************'
    Send-Command "MAIL FROM:<$from>" '250'
    Send-Command "RCPT TO:<$to>" '250'
    Send-Command 'DATA' '354'

    $date = Get-Date -Format 'dd/MM/yyyy HH:mm:ss'
    Send-Line "From: $from"
    Send-Line "To: $to"
    Send-Line "Subject: Test gui mail bang openssl ($date)"
    Send-Line ''
    Send-Line 'Xin chao, day la email gui bang mot phien openssl s_client.'
    # Gmail quet noi dung truoc khi tra 250, co the mat vai chuc giay.
    Send-Command '.' '250' '.' 90

    Send-Command 'QUIT' '221'
    Write-Host "`nGui email thanh cong." -ForegroundColor Green
} finally {
    $authB64 = $null
    if (-not $proc.HasExited) { $proc.Kill() }
    $rawLog.Dispose()
}
