# Run in a fresh Windows PowerShell process after the Release x64 build.
# The server uses a temporary configuration and an OS-assigned loopback port.
#Requires -Version 5.1
param([string]$ServerExe = "$PSScriptRoot\..\install-build\IL2-SR-Server.exe")

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..").Path
$binary = (Resolve-Path $ServerExe).Path
$working = [Environment]::CurrentDirectory
$temp = [IO.Directory]::CreateDirectory((Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())))
$sockets = [Collections.Generic.List[Net.Sockets.TcpClient]]::new()

function Connect-Pilot($guid, $side, $address = '127.0.0.1') {
    $tcp = [Net.Sockets.TcpClient]::new([Net.IPEndPoint]::new([Net.IPAddress]::Parse($address), 0))
    $sockets.Add($tcp)
    $tcp.ReceiveTimeout = 4000
    $tcp.Connect($server.Endpoint)
    $stream = $tcp.GetStream()
    $writer = [IO.StreamWriter]::new($stream, [Text.UTF8Encoding]::new($false))
    $writer.AutoFlush = $true
    $writer.WriteLine((@{
        ServerType = 'IL2-SRS'; Version = '1.0.5.1'; MsgType = 2
        Client = @{ ClientGuid = $guid; Name = $guid; Coalition = $side }
    } | ConvertTo-Json -Compress))
    return [IO.StreamReader]::new($stream)
}

function Read-Sync($reader) {
    do {
        $line = $reader.ReadLine()
        if (!$line) { throw 'Connection closed before SYNC' }
        $message = $line | ConvertFrom-Json
    } while ($message.MsgType -ne 2)
    return $message.Clients
}

try {
    [Environment]::CurrentDirectory = $temp.FullName
    Add-Type -AssemblyName PresentationFramework
    [void][Reflection.Assembly]::LoadFrom("$root\packages\Caliburn.Micro.Core.3.1.0\lib\net45\Caliburn.Micro.dll")
    [void][Reflection.Assembly]::LoadFrom("$root\IL2-SR-CommonTests\bin\x64\Release\DCS-SR-Common.dll")
    [void][Reflection.Assembly]::LoadFrom($binary)
    $store = [Ciribob.IL2.SimpleRadio.Standalone.Server.Settings.ServerSettingsStore]::Instance
    $keys = [Ciribob.IL2.SimpleRadio.Standalone.Common.Setting.ServerSettingsKeys]
    $store.SetServerSetting($keys::SERVER_PORT, 0)
    $store.SetServerSetting($keys::UPNP_ENABLED, $false)
    $roster = Join-Path $temp.FullName 'pilots.json'
    [IO.File]::WriteAllText($roster, '{"players":[{"name":"Pilot","coalitionCode":1,"callsign":"ONE","Vehicle":"Mosquito","Airfield":"Bierset"}]}')
    $store.SetGeneralSetting($keys::ASSIGNED_CALLSIGNS_JSON_FILE, $roster)
    $clients = [Collections.Concurrent.ConcurrentDictionary[string,Ciribob.IL2.SimpleRadio.Standalone.Common.Network.SRClient]]::new()
    $server = [Ciribob.IL2.SimpleRadio.Standalone.Server.Network.ServerSync]::new(
        $clients, [Collections.Generic.HashSet[Net.IPAddress]]::new(), [Caliburn.Micro.EventAggregator]::new())
    $server.Endpoint.Address = [Net.IPAddress]::Loopback
    $server.StartListening()
    $first = Connect-Pilot Pilot 1
    $null = Read-Sync $first
    $clients['Pilot'].Muted = $true
    $owner = $clients['Pilot'].ClientSession
    $other = Connect-Pilot Pilot 2 '127.0.0.2'
    if ($null -ne $other.ReadLine() -or $owner -ne $clients['Pilot'].ClientSession) {
        throw 'Another address was allowed to replace a connected pilot'
    }
    $replacement = Connect-Pilot Pilot 1
    $null = Read-Sync $replacement
    while ($null -ne $first.ReadLine()) { } # Drain messages queued before the takeover.
    if ($clients.Count -ne 1 -or !$clients['Pilot'].Muted -or $owner -eq $clients['Pilot'].ClientSession) {
        throw 'Reconnect failed to transfer ownership and preserve the mute'
    }
    $timeout = [DateTime]::UtcNow.AddSeconds(5)
    while ($clients['Pilot'].AssignedAirfield -ne 'Bierset') {
        if ([DateTime]::UtcNow -gt $timeout) { throw 'Roster did not load' }
        Start-Sleep -Milliseconds 50
    }
    foreach ($side in 1, 2, 0) {
        $reader = Connect-Pilot "Observer$side" $side
        $pilot = Read-Sync $reader | Where-Object ClientGuid -eq 'Pilot'
        if (!$pilot) { throw 'Reconnected player missing from SYNC' }
        if ($side -eq 1) {
            if ($pilot.AssignedCallsign -ne 'ONE' -or $pilot.AssignedVehicle -ne 'Mosquito' -or $pilot.AssignedAirfield -ne 'Bierset') {
                throw 'Friendly assignment missing'
            }
        } elseif ($pilot.psobject.Properties.Name -match '^Assigned') {
            throw "Private fields sent to coalition $side"
        }
    }
    'Desktop reconnect, address ownership, mute retention and roster privacy passed.'
} finally {
    if ($server) { $server.RequestStop() }
    foreach ($socket in $sockets) { $socket.Dispose() }
    [Environment]::CurrentDirectory = $working
    if ($temp.Parent.FullName -eq [IO.Path]::GetTempPath().TrimEnd('\') -and $temp.Name -as [guid]) {
        Remove-Item -LiteralPath $temp.FullName -Recurse -Force
    }
}
