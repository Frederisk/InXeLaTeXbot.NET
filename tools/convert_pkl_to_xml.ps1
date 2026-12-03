#!/usr/bin/env -S pwsh -nop

<#
.SYNOPSIS
Converts the legacy JSON databases under pkl/ into resources/users.xml.

.DESCRIPTION
Merges pkl/users.json (known users), pkl/options.json (DPI and caption preference) and
pkl/preambles.json (custom preambles) into the unified XML store used by the bot.
The output leaves the engine unset so that resources/settings.xml applies.
#>
[CmdletBinding()]
param(
    [String]$PklDirectory = [IO.Path]::Combine($PSScriptRoot, '..', 'pkl'),
    [String]$OutputPath = [IO.Path]::Combine($PSScriptRoot, '..', 'resources', 'users.xml')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Read-JsonDatabase {
    param([Parameter(Mandatory)][String]$Path)

    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        return @{}
    }

    $json = Get-Content -LiteralPath $Path -Raw -Encoding utf8
    if ([String]::IsNullOrWhiteSpace($json)) {
        return @{}
    }

    return ($json | ConvertFrom-Json -AsHashtable)
}

$users = Read-JsonDatabase -Path ([IO.Path]::Combine($PklDirectory, 'users.json'))
$options = Read-JsonDatabase -Path ([IO.Path]::Combine($PklDirectory, 'options.json'))
$preambles = Read-JsonDatabase -Path ([IO.Path]::Combine($PklDirectory, 'preambles.json'))

$records = [System.Collections.Generic.SortedDictionary[Int64, Object]]::new()

foreach ($key in $users.Keys) {
    $userId = [Int64]$key
    if (-not $records.ContainsKey($userId)) {
        $records[$userId] = @{}
    }
}

foreach ($key in $options.Keys) {
    $userId = [Int64]$key
    if (-not $records.ContainsKey($userId)) {
        $records[$userId] = @{}
    }

    $option = $options[$key]
    if ($null -ne $option['dpi']) {
        $records[$userId]['dpi'] = [Int64]$option['dpi']
    }

    if ($null -ne $option['show_code_in_caption']) {
        $records[$userId]['show_code_in_caption'] = [Boolean]$option['show_code_in_caption']
    }
}

foreach ($key in $preambles.Keys) {
    $userId = [Int64]$key
    if (-not $records.ContainsKey($userId)) {
        $records[$userId] = @{}
    }

    $records[$userId]['preamble'] = [String]$preambles[$key]
}

$fullOutputPath = [IO.Path]::GetFullPath($OutputPath)
$outputDirectory = [IO.Path]::GetDirectoryName($fullOutputPath)
if (-not [String]::IsNullOrEmpty($outputDirectory)) {
    [IO.Directory]::CreateDirectory($outputDirectory) | Out-Null
}

$temporaryPath = $fullOutputPath + '.tmp'
$settings = [System.Xml.XmlWriterSettings]::new()
$settings.Encoding = [System.Text.UTF8Encoding]::new($false)
$settings.Indent = $true
$settings.NewLineChars = [Environment]::NewLine

$invariant = [Globalization.CultureInfo]::InvariantCulture
$writer = [System.Xml.XmlWriter]::Create($temporaryPath, $settings)
try {
    $writer.WriteStartDocument()
    $writer.WriteStartElement('users')

    foreach ($entry in $records.GetEnumerator()) {
        $record = $entry.Value
        $writer.WriteStartElement('user')
        $writer.WriteAttributeString('id', $entry.Key.ToString($invariant))

        if ($record.ContainsKey('preamble')) {
            $writer.WriteElementString('preamble', [String]$record['preamble'])
        }

        if ($record.ContainsKey('dpi')) {
            $writer.WriteElementString('dpi', ([Int64]$record['dpi']).ToString($invariant))
        }

        if ($record.ContainsKey('show_code_in_caption')) {
            $caption = if ([Boolean]$record['show_code_in_caption']) { 'true' } else { 'false' }
            $writer.WriteElementString('show_code_in_caption', $caption)
        }

        $writer.WriteEndElement()
    }

    $writer.WriteEndElement()
    $writer.WriteEndDocument()
} finally {
    $writer.Dispose()
}

try {
    [IO.File]::Move($temporaryPath, $fullOutputPath, $true)
} catch {
    if (Test-Path -LiteralPath $temporaryPath) {
        Remove-Item -LiteralPath $temporaryPath -Force
    }

    throw
}

Write-Host "Converted $($records.Count) user(s) into $fullOutputPath"
Write-Host "  users: $($users.Count), options: $($options.Count), preambles: $($preambles.Count)"
