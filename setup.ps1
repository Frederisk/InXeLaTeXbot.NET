#!/usr/bin/env -S pwsh -nop

using namespace System;
using namespace System.IO;

[String]$resourcePath = [Path]::Combine('.', 'resources');

@('options', 'preambles', 'users') | ForEach-Object -Process {
    [String]$target = [Path]::Combine($resourcePath, "$_.json");
    if (-not (Test-Path -Path $target)) {
        Set-Content -Path $target -Value '{}' -Encoding utf8NoBOM;
    }
}
