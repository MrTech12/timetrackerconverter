# Time Tracker Converter

A web application that migrates time tracking records from [Traggo](https://traggo.net/) to [TimeTagger](https://timetagger.app/). This tool simplifies the process of switching time tracking systems by handling data import, tag mapping, and automated synchronization.

> **Disclaimer**: This project is an independent third-party tool and is not associated with, endorsed by, or affiliated with Traggo or TimeTagger. Use at your own risk.

## Overview

Time Tracker Converter is designed to help users seamlessly transfer their time tracking data from Traggo (SQLite-based desktop application) to TimeTagger (web-based time tracking platform). The application provides:

- **Upload & Parse**: Import Traggo SQLite database files
- **User Selection**: Choose which user's data to import
- **Tag Mapping**: Define how Traggo tags should be converted to TimeTagger hashtags
- **Preview**: Review records before syncing
- **Automated Sync**: Background worker that uploads records to TimeTagger in batches
- **Progress Tracking**: Real-time sync status and completion results

## Technologies

### Backend
- **Framework**: ASP.NET Core MVC (.NET 10)
- **Language**: C#
- **Database**: SQLite (for reading Traggo exports)
- **HTTP Client**: Built-in .NET HTTP client for TimeTagger API integration

### Frontend
- **Markup**: Razor Views (ASP.NET Core MVC)
- **Styling**: CSS (static files in `wwwroot`)
- **JavaScript**: Client-side interactions

### External APIs
- **TimeTagger API**: REST API for uploading time tracking records

## Architecture

The project follows a layered architecture pattern for separation of concerns:

### Project Structure

```
src/
├── timetrackerconverter.Core/          # Business logic & domain models
├── timetrackerconverter.Infrastructure/# API clients & data access
├── timetrackerconverter.MVC/           # Web UI & controllers
└── timetrackerconverter.Test/          # Tests
```

### Key Components

**Core Layer (Business Logic)**
- `SyncService`: Orchestrates the sync process, handles batching (25 records per batch)
- `RecordMapper`: Converts Traggo time spans to TimeTagger records using tag mappings
- `Domain Models`: `TimeTaggerRecord`, `TagMapping`, `TraggoUser`, `TimeSpan`

**Infrastructure Layer (External Integration)**
- `TimeTaggerApiClient`: Communicates with TimeTagger's REST API
- `TraggoSqliteImportReader`: Reads from Traggo's SQLite database export
- `SyncWorkerService`: Background hosted service that processes sync queue
- `TagMappingStore`: Persists tag mappings to disk

**MVC Layer (Presentation)**
- `ImportController`: Handles the 7-step import workflow
- Views: Step-by-step UI for upload, user selection, tag mapping, preview, and results

## Program Flow

The import process follows a 7-step workflow:

### Step 1: Upload Traggo Database
**Action**: User uploads a `.db` file (Traggo SQLite export)
- Validates file extension
- Stores file in `App_Data/imports/` directory
- Creates an import session with unique ID

### Step 2: Select User
**Action**: Displays all users from the Traggo database
- Reads user list from the SQLite database
- User selects which user's data to import
- Session stores selected user ID

### Step 3: Map Tags
**Action**: Map Traggo tags to TimeTagger hashtags
- Reads distinct tags from the selected user's time spans
- Loads any previously saved mappings (for reuse across imports)
- User configures how each tag should map to a TimeTagger hashtag
- Mappings are persisted to `App_Data/mappings.json` for future imports

### Step 4: Preview
**Action**: Review data before syncing
- Reads all time spans for the selected user
- Applies tag mappings
- Filters out "still running" spans (not yet completed)
- Displays summary: total spans, skipped spans, preview of records

### Step 5: Enqueue Sync
**Action**: User confirms and starts sync process
- Creates sync job and queues it for background processing
- Redirects to progress monitoring page

### Step 6: Monitor Sync Progress
**Action**: Real-time progress updates
- Background `SyncWorkerService` processes the queue
- Displays progress: records synced, success/failure counts
- Auto-redirects to results when complete

### Step 7: View Results
**Action**: Final summary of import results
- Shows total synced records
- Lists any failed records with error details
- Option to review logs or start a new import

## Data Flow Diagram

```
User Upload
    ↓
Validate .db File
    ↓
Read Traggo SQLite Database
    ↓
Display Users → User Selects User
    ↓
Extract Tags from Time Spans
    ↓
User Maps Tags → Save Tag Mappings
    ↓
Preview Records (with mapped tags)
    ↓
User Confirms Sync
    ↓
SyncWorkerService (Background Job)
    ├─ Batch Records (25 per batch)
    ├─ Send to TimeTagger API
    ├─ Track Progress
    └─ Log Results
    ↓
Display Results & Summary
```

## Setup Instructions

### Prerequisites
- .NET 10 SDK or later
- A running TimeTagger instance accessible via HTTP(S)
- Valid TimeTagger API token
- Traggo SQLite database export (`.db` file)

### Installation & Configuration

#### 1. Clone the Repository
```bash
git clone <repository-url>
cd timetrackerconverter
```

#### 2. Install Dependencies
```bash
dotnet restore
```

#### 3. Configure TimeTagger Connection

Edit `src/timetrackerconverter.MVC/appsettings.json`:

```json
{
  "TimeTagger": {
    "BaseUrl": "https://your-timetagger-instance/timetagger",
    "ApiToken": "your-timetagger-api-token"
  }
}
```

**How to get TimeTagger API Token:**
1. Log in to your TimeTagger instance
2. Go to Settings → API Token
3. Generate a new token and copy it

#### 4. Create App_Data Directory
The application automatically creates the `App_Data` directory if it doesn't exist. This stores:
- Uploaded Traggo files
- Tag mapping configurations
- Sync logs

#### 5. Run the Application

**Development:**
```bash
cd src/timetrackerconverter.MVC
dotnet run
```

The application will start on `https://localhost:5001` and verify connection to TimeTagger at startup.

### First-Time Setup Checklist

- [ ] Ensure .NET 10 is installed: `dotnet --version`
- [ ] Configure TimeTagger connection in `appsettings.json`
- [ ] Verify TimeTagger is accessible from the application host
- [ ] Run the application and check startup logs for connection verification
- [ ] Export your Traggo database to a `.db` file
- [ ] Upload the file and follow the import workflow

## Troubleshooting

### Connection to TimeTagger fails at startup
- Verify `BaseUrl` is correct and accessible
- Check `ApiToken` is valid and not expired
- Confirm network connectivity to TimeTagger instance
- Review logs for detailed error messages

### Tags not mapping correctly
- Check tag mapping file: `App_Data/mappings.json`
- Verify TimeTagger hashtag format (should start with `#`)
- Re-run tag mapping step to update mappings

### Import process stalls
- Check application logs for sync worker errors
- Verify TimeTagger API is responsive
- Monitor network connectivity
- Check disk space for file uploads

## Development

### Running Tests
```bash
cd src/timetrackerconverter.Test
dotnet test
```

## Support

For issues, questions, or contributions, please open an issue or pull request in the repository.
