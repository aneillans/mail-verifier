#!/usr/bin/env pwsh
<#
.SYNOPSIS
Downloads failed and bounced messages from Lettermint for the Soft Failures upload.

.DESCRIPTION
With a .csv OutputPath the file has one row per To recipient and the columns the Admin > Soft Failures
upload reads: email, delivered, response, code. delivered is 1 for delivered, opened and clicked messages
(which clears an earlier failure on upload) and 0 for everything else. response and code carry the
Lettermint status; the message list has no bounce text, and fetching it would cost one request per message.
Any other extension writes the message records as JSON.

.EXAMPLE
pwsh -File scripts/Get-LettermintFailedEmails.ps1 -TeamToken $token -FromDate 2026-12-01 -OutputPath lettermint-failed.csv
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$TeamToken,

    [string]$BaseUrl = 'https://api.lettermint.co/v1',

    [ValidateRange(1, 200)]
    [int]$PageSize = 100,

    # One or more statuses to pull from message activity.
    [ValidateSet('pending', 'queued', 'suppressed', 'processed', 'delivered', 'opened', 'clicked', 'soft_bounced', 'hard_bounced', 'spam_complaint', 'failed', 'blocked', 'policy_rejected', 'unsubscribed')]
    [string[]]$Statuses = @('failed', 'hard_bounced', 'soft_bounced', 'blocked', 'policy_rejected', 'spam_complaint', 'suppressed'),

    [ValidateSet('inbound', 'outbound')]
    [string]$Type = 'outbound',

    [string]$Search,
    [string]$RouteId,
    [string]$DomainId,
    [string]$Tag,
    [string]$FromEmail,
    [string]$Subject,
    [string]$FromDate,
    [string]$ToDate,

    [ValidateSet('type', '-type', 'status', '-status', 'from_email', '-from_email', 'subject', '-subject', 'created_at', '-created_at', 'status_changed_at', '-status_changed_at')]
    [string]$Sort = '-created_at',

    # Optional output path. Use .csv for CSV; any other extension writes JSON.
    [string]$OutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function New-QueryString {
    param(
        [Parameter(Mandatory = $true)]
        [hashtable]$Parameters
    )

    $pairs = foreach ($entry in $Parameters.GetEnumerator()) {
        if ($null -eq $entry.Value) {
            continue
        }

        $name = [Uri]::EscapeDataString([string]$entry.Key)
        $value = [Uri]::EscapeDataString([string]$entry.Value)
        "$name=$value"
    }

    return ($pairs -join '&')
}

$DeliveredStatuses = @('delivered', 'opened', 'clicked')

function Get-RecipientEmails {
    param(
        [AllowNull()]
        [object]$Recipients
    )

    if ($null -eq $Recipients) {
        return @()
    }

    return @($Recipients | ForEach-Object { $_.email } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
}

function Join-RecipientEmails {
    param(
        [AllowNull()]
        [object]$Recipients
    )

    if ($null -eq $Recipients) {
        return ''
    }

    return ((Get-RecipientEmails -Recipients $Recipients) -join ';')
}

function Invoke-LettermintGet {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Uri,

        [Parameter(Mandatory = $true)]
        [hashtable]$Headers
    )

    try {
        # Force HTTP/1.1 to avoid occasional HTTP/2 framing errors in some environments.
        return Invoke-RestMethod -Method Get -Uri $Uri -Headers $Headers -HttpVersion '1.1'
    }
    catch {
        $curlPath = Get-Command curl -ErrorAction SilentlyContinue
        if ($null -eq $curlPath) {
            throw
        }

        Write-Verbose 'Invoke-RestMethod failed; retrying with curl fallback.'

        $authHeader = [string]$Headers['Authorization']
        $acceptHeader = [string]$Headers['Accept']

        $responseJson = & $curlPath.Source --silent --show-error --fail --http1.1 `
            -H "Authorization: $authHeader" `
            -H "Accept: $acceptHeader" `
            "$Uri"

        return ($responseJson | ConvertFrom-Json)
    }
}

$headers = @{
    'Accept' = 'application/json'
    'Authorization' = "Bearer $TeamToken"
    'User-Agent' = 'mail-verifier/lettermint-script'
}

# Deduplicate across multiple requested statuses.
$messagesById = @{}

foreach ($status in $Statuses) {
    $cursor = $null

    while ($true) {
        $query = @{
            'page[size]' = $PageSize
            'sort' = $Sort
            'filter[type]' = $Type
            'filter[status]' = $status
        }

        if ($PSBoundParameters.ContainsKey('Search')) { $query['filter[search]'] = $Search }
        if ($PSBoundParameters.ContainsKey('RouteId')) { $query['filter[route_id]'] = $RouteId }
        if ($PSBoundParameters.ContainsKey('DomainId')) { $query['filter[domain_id]'] = $DomainId }
        if ($PSBoundParameters.ContainsKey('Tag')) { $query['filter[tag]'] = $Tag }
        if ($PSBoundParameters.ContainsKey('FromEmail')) { $query['filter[from_email]'] = $FromEmail }
        if ($PSBoundParameters.ContainsKey('Subject')) { $query['filter[subject]'] = $Subject }
        if ($PSBoundParameters.ContainsKey('FromDate')) { $query['filter[from_date]'] = $FromDate }
        if ($PSBoundParameters.ContainsKey('ToDate')) { $query['filter[to_date]'] = $ToDate }
        if ($null -ne $cursor -and $cursor -ne '') { $query['page[cursor]'] = $cursor }

        $queryString = New-QueryString -Parameters $query
        $requestUri = "$($BaseUrl.TrimEnd('/'))/messages?$queryString"

        Write-Verbose "Requesting: $requestUri"
        $response = Invoke-LettermintGet -Uri $requestUri -Headers $headers

        if ($null -eq $response -or $null -eq $response.data) {
            break
        }

        foreach ($message in @($response.data)) {
            if ($null -eq $message.id) {
                continue
            }

            $messagesById[[string]$message.id] = [pscustomobject]@{
                id         = $message.id
                type       = $message.type
                status     = $message.status
                from_email = $message.from_email
                from_name  = $message.from_name
                subject    = $message.subject
                to_emails  = (Join-RecipientEmails -Recipients $message.to)
                cc_emails  = (Join-RecipientEmails -Recipients $message.cc)
                bcc_emails = (Join-RecipientEmails -Recipients $message.bcc)
                tag        = $message.tag
                created_at = $message.created_at
            }
        }

        if ($null -eq $response.next_cursor -or [string]::IsNullOrWhiteSpace([string]$response.next_cursor)) {
            break
        }

        $cursor = [string]$response.next_cursor
    }
}

$results = @($messagesById.Values)

# Keep newest first if created_at is populated.
$results = @($results | Sort-Object -Property created_at -Descending)

if ($PSBoundParameters.ContainsKey('OutputPath')) {
    $outputDir = Split-Path -Path $OutputPath -Parent
    if (-not [string]::IsNullOrWhiteSpace($outputDir) -and -not (Test-Path -Path $outputDir)) {
        New-Item -ItemType Directory -Path $outputDir -Force | Out-Null
    }

    if ([IO.Path]::GetExtension($OutputPath).ToLowerInvariant() -eq '.csv') {
        $rows = foreach ($message in $results) {
            $delivered = if ($DeliveredStatuses -contains [string]$message.status) { 1 } else { 0 }
            foreach ($email in ([string]$message.to_emails -split ';')) {
                if ([string]::IsNullOrWhiteSpace($email)) {
                    continue
                }

                [pscustomobject]@{
                    email      = $email.Trim()
                    delivered  = $delivered
                    response   = "Lettermint: $($message.status)"
                    code       = $message.status
                    message_id = $message.id
                    subject    = $message.subject
                    created_at = if ($message.created_at -is [DateTime]) { $message.created_at.ToUniversalTime().ToString('o') } else { $message.created_at }
                }
            }
        }

        $rows = @($rows)
        $rows | Export-Csv -Path $OutputPath
        Write-Host "Wrote $($rows.Count) recipient row(s) from $($results.Count) message(s) to $OutputPath"
    }
    else {
        $results | ConvertTo-Json -Depth 8 | Set-Content -Path $OutputPath
        Write-Host "Wrote $($results.Count) message(s) to $OutputPath"
    }
}
else {
    $results
}
