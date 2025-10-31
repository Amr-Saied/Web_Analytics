# Web Analytics Data Seeding Script
# This script reads GA and PSI mock JSON files and sends JSON content to the API ingest endpoint
# The API uses adapters to parse JSON, combine the data, and publish to RabbitMQ

$apiUrl = "http://localhost:5068/api/analytics/ingest"
$gaPath = "seed\ga"
$psiPath = "seed\psi"

Write-Host "Starting data seeding process..." -ForegroundColor Green
Write-Host "API Endpoint: $apiUrl" -ForegroundColor Cyan
Write-Host ""

# Get all GA files
$gaFiles = Get-ChildItem -Path $gaPath -Filter "*.json"

$totalProcessed = 0
$totalSuccess = 0
$totalFailed = 0

foreach ($gaFile in $gaFiles) {
    Write-Host "Processing GA file: $($gaFile.Name)" -ForegroundColor Yellow
    
    # Read GA data (now an array)
    $gaDataArray = Get-Content -Path $gaFile.FullName | ConvertFrom-Json
    
    # Find matching PSI file (same page name)
    $psiFileName = $gaFile.Name
    $psiFilePath = Join-Path $psiPath $psiFileName
    
    if (Test-Path $psiFilePath) {
        Write-Host "  Found matching PSI file: $psiFileName" -ForegroundColor Green
        
        # Read PSI data (now an array)
        $psiDataArray = Get-Content -Path $psiFilePath | ConvertFrom-Json
        
        # Process each GA entry
        foreach ($gaData in $gaDataArray) {
            # Find matching PSI entry by date
            $psiData = $psiDataArray | Where-Object { $_.date -eq $gaData.date }
            
            if ($psiData) {
                # Convert GA and PSI entries to JSON strings (API will use adapters to parse these)
                $gaJson = $gaData | ConvertTo-Json -Compress
                $psiJson = $psiData | ConvertTo-Json -Compress
                
                # Prepare request with GA and PSI JSON strings
                $requestBody = @{
                    gaDataJson = $gaJson
                    psiDataJson = $psiJson
                }
                
                # Convert request to JSON
                $jsonBody = $requestBody | ConvertTo-Json -Depth 10
                
                Write-Host "  Processing: Page=$($gaData.page), Date=$($gaData.date), Users=$($gaData.users)" -ForegroundColor Cyan
                
                # Post to API (API will use adapters to parse, combine, and publish to RabbitMQ)
                try {
                    $response = Invoke-RestMethod -Uri $apiUrl -Method Post -Body $jsonBody -ContentType "application/json" -ErrorAction Stop
                    Write-Host "    Successfully posted to API" -ForegroundColor Green
                    $totalSuccess++
                }
                catch {
                    Write-Host "    Failed to post to API: $($_.Exception.Message)" -ForegroundColor Red
                    Write-Host "    Note: Make sure the API is running and the endpoint exists" -ForegroundColor Yellow
                    $totalFailed++
                }
                
                $totalProcessed++
            }
            else {
                Write-Host "  No matching PSI entry found for date: $($gaData.date)" -ForegroundColor Yellow
                $totalFailed++
            }
        }
    }
    else {
        Write-Host "  No matching PSI file found for: $psiFileName" -ForegroundColor Yellow
        # Count GA entries as failed
        $totalFailed += $gaDataArray.Count
    }
    
    Write-Host ""
}

Write-Host "Seeding process completed!" -ForegroundColor Green
Write-Host "Total processed: $totalProcessed | Success: $totalSuccess | Failed: $totalFailed" -ForegroundColor Cyan
