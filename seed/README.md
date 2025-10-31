# Seed Script Documentation

## Overview

The `seed.ps1` script is a PowerShell script that reads mock Google Analytics (GA) and PageSpeed Insights (PSI) JSON files, combines them into a standard format, and posts the combined data to the Web Analytics API ingest endpoint.

## Purpose

This script simulates the data ingestion process by:

1. Reading GA mock data files (traffic metrics: users, sessions, views)
2. Reading matching PSI mock data files (performance metrics: performanceScore, LCP_ms)
3. Combining GA + PSI data for the same page and date
4. Posting the combined data to the API endpoint

## File Structure

### Input Files Location

- **GA files**: `seed/ga/*.json` (e.g., `home.json`, `products.json`, `about.json`, `contact.json`)
- **PSI files**: `seed/psi/*.json` (matching filenames as GA files)

### JSON File Format

#### GA File Format (Array of objects)

```json
[
  {
    "date": "2025-10-20",
    "page": "/home",
    "users": 120,
    "sessions": 150,
    "views": 310
  },
  {
    "date": "2025-10-21",
    "page": "/home",
    "users": 135,
    "sessions": 165,
    "views": 340
  }
]
```

#### PSI File Format (Array of objects)

```json
[
  {
    "date": "2025-10-20",
    "page": "/home",
    "performanceScore": 0.92,
    "LCP_ms": 2100
  },
  {
    "date": "2025-10-21",
    "page": "/home",
    "performanceScore": 0.91,
    "LCP_ms": 2150
  }
]
```

## How It Works

### Step-by-Step Process

1. **Initialization**

   - Sets API endpoint URL: `http://localhost:5000/api/analytics/ingest`
   - Defines paths for GA and PSI files
   - Initializes counters for tracking (processed, success, failed)

2. **File Discovery**

   - Scans `seed/ga/` directory for all `.json` files
   - Processes each GA file one by one

3. **Matching Process**

   - For each GA file (e.g., `home.json`):
     - Looks for matching PSI file with same name (e.g., `seed/psi/home.json`)
     - If found, proceeds to combine data
     - If not found, logs warning and skips

4. **Data Combination**

   - Reads GA data array from file
   - Reads PSI data array from matching file
   - For each GA entry:
     - Finds matching PSI entry by **date**
     - Combines into standard format:
       ```json
       {
         "page": "/home",
         "date": "2025-10-20",
         "users": 120,
         "sessions": 150,
         "views": 310,
         "performanceScore": 0.92,
         "LCP_ms": 2100
       }
       ```

5. **API Posting**

   - Converts combined data to JSON
   - Posts to API endpoint via HTTP POST
   - Logs success or failure
   - Updates counters

6. **Summary**
   - Displays final statistics: total processed, success count, failed count

## Usage

### Prerequisites

- PowerShell (Windows)
- API must be running on `http://localhost:5068`
- API endpoint `/api/analytics/ingest` must exist

### Running the Script

```powershell
# Navigate to project root
cd E:\Project_2\Web_Analytics

# Run the script
.\seed\seed.ps1
```

### Expected Output

```
Starting data seeding process...
API Endpoint: http://localhost:5068/api/analytics/ingest

Processing GA file: home.json
  Found matching PSI file: home.json
  Processing: Page=/home, Date=2025-10-20, Users=120
    ✓ Successfully posted to API
  Processing: Page=/home, Date=2025-10-21, Users=135
    ✓ Successfully posted to API

Processing GA file: products.json
  Found matching PSI file: products.json
  Processing: Page=/products, Date=2025-10-20, Users=200
    ✓ Successfully posted to API
  ...

Seeding process completed!
Total processed: 6 | Success: 6 | Failed: 0
```

## Error Handling

- **Missing PSI file**: Logs warning, skips that GA file
- **Missing PSI entry for date**: Logs warning, skips that entry
- **API connection error**: Logs error message, continues with next entry
- **API not running**: All posts will fail, but script continues processing

## Notes

- The script processes **all entries** in each GA file
- GA and PSI files must have **matching filenames** (e.g., both `home.json`)
- GA and PSI entries are matched by **date** within each file
- The script uses colored output for better readability:
  - Green: Success messages
  - Yellow: Warnings
  - Red: Errors
  - Cyan: Information

## Example Scenario

Given:

- `seed/ga/home.json` with 2 entries (dates: 2025-10-20, 2025-10-21)
- `seed/psi/home.json` with 2 entries (dates: 2025-10-20, 2025-10-21)

The script will:

1. Read `home.json` from GA folder
2. Find matching `home.json` in PSI folder
3. Combine entry 1 (2025-10-20) from GA with entry 1 (2025-10-20) from PSI → Post
4. Combine entry 2 (2025-10-21) from GA with entry 2 (2025-10-21) from PSI → Post
5. Result: 2 API posts for `/home` page
