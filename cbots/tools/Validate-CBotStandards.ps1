param(
    [Parameter(Mandatory = $true)]
    [string]$ProjectDirectory
)

$ErrorActionPreference = 'Stop'

$sourceFiles = Get-ChildItem -LiteralPath $ProjectDirectory -Recurse -Filter '*.cs' |
    Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' }

if (-not $sourceFiles) {
    exit 0
}

$isRobotProject = $false
foreach ($file in $sourceFiles) {
    if (Select-String -LiteralPath $file.FullName -Pattern '\[Robot\s*\(' -Quiet) {
        $isRobotProject = $true
        break
    }
}

if (-not $isRobotProject) {
    exit 0
}

$errors = [System.Collections.Generic.List[string]]::new()

function Add-ValidationError {
    param(
        [string]$FilePath,
        [int]$LineNumber,
        [string]$Message
    )

    $relativePath = Get-RelativePath -Base $ProjectDirectory -Path $FilePath
    $errors.Add("${relativePath}:${LineNumber}: $Message")
}

function Get-RelativePath {
    param(
        [string]$Base,
        [string]$Path
    )

    $baseUri = [System.Uri]::new($Base.TrimEnd('\') + '\')
    $pathUri = [System.Uri]::new($Path)
    return [System.Uri]::UnescapeDataString($baseUri.MakeRelativeUri($pathUri).ToString()).Replace('/', '\')
}

function Get-PreviousXmlBlock {
    param(
        [string[]]$Lines,
        [int]$StartIndex
    )

    $index = $StartIndex - 1
    while ($index -ge 0 -and [string]::IsNullOrWhiteSpace($Lines[$index])) {
        $index--
    }

    $block = [System.Collections.Generic.List[string]]::new()
    while ($index -ge 0 -and $Lines[$index].TrimStart().StartsWith('///')) {
        $block.Insert(0, $Lines[$index])
        $index--
    }

    return ($block -join "`n")
}

function Get-MethodSignature {
    param(
        [string[]]$Lines,
        [int]$StartIndex
    )

    $signature = $Lines[$StartIndex].Trim()
    $index = $StartIndex
    $openCount = ([regex]::Matches($signature, '\(')).Count
    $closeCount = ([regex]::Matches($signature, '\)')).Count

    while ($openCount -gt $closeCount -and $index + 1 -lt $Lines.Count) {
        $index++
        $nextLine = $Lines[$index].Trim()
        $signature += ' ' + $nextLine
        $openCount += ([regex]::Matches($nextLine, '\(')).Count
        $closeCount += ([regex]::Matches($nextLine, '\)')).Count
    }

    return $signature
}

foreach ($file in $sourceFiles) {
    $lines = Get-Content -LiteralPath $file.FullName -Encoding UTF8
    $classNames = [System.Collections.Generic.HashSet[string]]::new()

    foreach ($line in $lines) {
        if ($line.Trim() -match '^(public|private|protected|internal)?\s*(sealed\s+|abstract\s+|static\s+|partial\s+)*class\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)') {
            [void]$classNames.Add($Matches['name'])
        }
    }

    for ($index = 0; $index -lt $lines.Count; $index++) {
        $trimmed = $lines[$index].Trim()

        if ($trimmed -match '^\[Parameter\("(?<name>[^"]+)"(?<rest>.*)\)\]$') {
            $displayName = $Matches['name']
            $rest = $Matches['rest']
            $xmlBlock = Get-PreviousXmlBlock -Lines $lines -StartIndex $index

            if ($displayName -notmatch '[\u4e00-\u9fff]') {
                Add-ValidationError $file.FullName ($index + 1) 'cTrader parameter display name must contain Chinese characters.'
            }

            if ($rest -notmatch 'Group\s*=\s*"(?<group>[^"]+)"') {
                Add-ValidationError $file.FullName ($index + 1) 'cTrader parameter must define a Chinese Group.'
            }
            elseif ($Matches['group'] -notmatch '[\u4e00-\u9fff]') {
                Add-ValidationError $file.FullName ($index + 1) 'cTrader parameter Group must contain Chinese characters.'
            }

            if ($xmlBlock -notmatch '<summary>[\s\S]+</summary>') {
                Add-ValidationError $file.FullName ($index + 1) 'cTrader parameter property must have a non-empty XML summary.'
            }

            continue
        }

        $methodPattern = '^(public|private|protected|internal)\s+(?:(?:static|override|virtual|abstract|sealed|async|new|extern|unsafe|partial)\s+)*(?<return>[A-Za-z_][A-Za-z0-9_<>,.?\[\]]*)\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*\('
        $constructorPattern = '^(public|private|protected|internal)\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*\('
        $isConstructor = $false

        if ($trimmed -match $methodPattern) {
            $returnType = $Matches['return']
            $methodName = $Matches['name']
        }
        elseif ($trimmed -match $constructorPattern -and $classNames.Contains($Matches['name'])) {
            $returnType = 'constructor'
            $methodName = $Matches['name']
            $isConstructor = $true
        }
        else {
            continue
        }

        $signature = Get-MethodSignature -Lines $lines -StartIndex $index
        $xmlBlock = Get-PreviousXmlBlock -Lines $lines -StartIndex $index

        if ($xmlBlock -notmatch '<summary>[\s\S]+</summary>') {
            Add-ValidationError $file.FullName ($index + 1) "Method $methodName must have a non-empty XML summary."
        }

        $parameterMatch = [regex]::Match($signature, '\((?<parameters>.*)\)')
        if ($parameterMatch.Success -and -not [string]::IsNullOrWhiteSpace($parameterMatch.Groups['parameters'].Value)) {
            $parameters = $parameterMatch.Groups['parameters'].Value -split ','
            foreach ($parameter in $parameters) {
                $cleanParameter = ($parameter -replace '=.*$', '').Trim()
                $tokens = $cleanParameter -split '\s+'
                $parameterName = $tokens[-1].Trim()
                if ($parameterName -and $xmlBlock -notmatch ('<param\s+name="' + [regex]::Escape($parameterName) + '">[\s\S]+</param>')) {
                    Add-ValidationError $file.FullName ($index + 1) "Parameter $parameterName on method $methodName needs a non-empty XML param entry."
                }
            }
        }

        if (-not $isConstructor -and $returnType -ne 'void' -and $xmlBlock -notmatch '<returns>[\s\S]+</returns>') {
            Add-ValidationError $file.FullName ($index + 1) "Non-void method $methodName must have a non-empty XML returns entry."
        }
    }
}

if ($errors.Count -gt 0) {
    Write-Error ("cBot standards validation failed:`n" + ($errors -join "`n"))
    exit 1
}

Write-Host 'cBot standards validation passed.'
