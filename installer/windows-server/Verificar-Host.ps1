[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$os = Get-CimInstance Win32_OperatingSystem
$computer = Get-CimInstance Win32_ComputerSystem
$processors = Get-CimInstance Win32_Processor
[pscustomobject]@{
    Windows = $os.Caption
    Build = $os.BuildNumber
    Arquitetura = $os.OSArchitecture
    Fabricante = $computer.Manufacturer
    Modelo = $computer.Model
    MemoriaGB = [math]::Round($computer.TotalPhysicalMemory / 1GB, 1)
    HypervisorDetectado = $computer.HypervisorPresent
} | Format-List
$processors | Select-Object Name, VirtualizationFirmwareEnabled, SecondLevelAddressTranslationExtensions, VMMonitorModeExtensions | Format-List
Get-PSDrive -PSProvider FileSystem | Select-Object Name, @{N='LivreGB';E={[math]::Round($_.Free/1GB,1)}} | Format-Table
if ($os.ProductType -eq 1) { Write-Warning 'Este roteiro foi preparado para Windows Server 2019.' }
if (Get-Command Get-WindowsFeature -ErrorAction SilentlyContinue) { Get-WindowsFeature Hyper-V | Format-Table Name, InstallState }
if (Get-Command Get-VMSwitch -ErrorAction SilentlyContinue) { Get-VMSwitch | Format-Table Name, SwitchType }
Write-Host 'Consulta concluida. Nenhum recurso, switch ou VM foi alterado.'
Write-Host 'Se o Windows Server for uma VM, confirme virtualizacao aninhada no hypervisor de origem.'
