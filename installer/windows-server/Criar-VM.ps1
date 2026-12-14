#Requires -RunAsAdministrator
#Requires -Modules Hyper-V
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$IsoPath,
    [Parameter(Mandatory)][string]$SwitchName,
    [Parameter(Mandatory)][string]$VmRoot,
    [string]$Name = 'Portal-Linux',
    [ValidateRange(2,64)][int]$MemoryGB = 4,
    [ValidateRange(2,64)][int]$CpuCount = 2,
    [ValidateRange(40,4096)][int]$DiskGB = 80
)
$ErrorActionPreference = 'Stop'
$iso = (Resolve-Path -LiteralPath $IsoPath).Path
if ([IO.Path]::GetExtension($iso) -ne '.iso') { throw 'Informe a ISO do Ubuntu Server.' }
$switch = Get-VMSwitch -Name $SwitchName -ErrorAction Stop
if ($switch.SwitchType -ne 'External') { throw 'Escolha um switch External existente, com acesso a LAN dos clientes.' }
if (Get-VM -Name $Name -ErrorAction SilentlyContinue) { throw "A VM $Name ja existe; nada foi sobrescrito." }
if ($Name -notmatch '^[a-zA-Z0-9_-]+$') { throw 'Use letras, numeros, hifen ou sublinhado no nome da VM.' }
$root = [IO.Path]::GetFullPath($VmRoot)
$vmPath = Join-Path $root $Name
if (Test-Path -LiteralPath $vmPath) { throw "O diretorio $vmPath ja existe; escolha outro destino." }
if ($PSCmdlet.ShouldProcess($vmPath, "Criar VM $Name, $MemoryGB GB RAM, $CpuCount CPUs, disco dinamico $DiskGB GB")) {
    New-Item -ItemType Directory -Path $vmPath | Out-Null
    $disk = Join-Path $vmPath "$Name.vhdx"
    New-VM -Name $Name -Generation 2 -MemoryStartupBytes ($MemoryGB * 1GB) -NewVHDPath $disk -NewVHDSizeBytes ($DiskGB * 1GB) -Path $vmPath -SwitchName $SwitchName | Out-Null
    Set-VMProcessor -VMName $Name -Count $CpuCount
    Set-VMMemory -VMName $Name -DynamicMemoryEnabled $false
    Set-VM -Name $Name -AutomaticStartAction StartIfRunning -AutomaticStopAction ShutDown
    Set-VMFirmware -VMName $Name -EnableSecureBoot On -SecureBootTemplate MicrosoftUEFICertificateAuthority
    Add-VMDvdDrive -VMName $Name -Path $iso
    $dvd = Get-VMDvdDrive -VMName $Name
    Set-VMFirmware -VMName $Name -FirstBootDevice $dvd
    Write-Host "VM criada e desligada: $Name. Abra o console Hyper-V e inicie para instalar o Ubuntu."
}
