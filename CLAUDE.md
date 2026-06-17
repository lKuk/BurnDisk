# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

BurnMedia is a Windows application for burning CDs and DVDs. It's built using .NET Framework 2.0 and uses IMAPI2 COM interop components to interface with optical drives. The application allows users to add files or folders, select an optical drive, and burn content to CD/DVD media.

## Architecture

### Core Components

1. **Main Form (BurnDiskForm.cs)**: 
   - Primary user interface that hosts the BurnDiskUC user control
   - Handles basic UI operations like adding files/directories

2. **User Control (BurnDiskUC.cs)**:
   - Main burning functionality implementation  
   - Manages optical drive detection and selection
   - Handles file system creation for burning
   - Controls the actual writing process using IMAPI2 COM components
   - Implements progress tracking and error handling during burn operations

3. **File System Items (DiskItem/ directory)**:
   - `IDiskItem.cs`: Interface defining disk items (files/directories)
   - `FileItem.cs`: Implementation for files with icon support
   - `DirectoryItem.cs`: Implementation for directories with recursive file processing

4. **IMAPI2 Interop**:
   - `Imapi2Interop.cs`: COM interop definitions for IMAPI2 interfaces
   - `BurnData.cs`: Data class for tracking burn progress and status

### Technical Details

- Uses .NET Framework 2.0 compatibility mode (v3.5 target)
- Relies on Windows IMAPI2 (Image Mastering API) for optical drive operations  
- Implements COM interop with IDiscMaster2, IDiscRecorder2, IDiscFormat2Data interfaces
- Supports multiple optical media types including CD-ROM, CD-R, CD-RW, DVD-ROM, DVD+R, DVD+RW, etc.
- Uses Windows Forms (WinForms) UI framework

## Key Features

1. **Media Detection**: Automatically detects available optical drives and their supported media types
2. **File Management**: Add files or entire directories for burning with drag-and-drop support
3. **Multi-session Support**: Supports multi-session DVD/CD operations  
4. **Burn Verification Options**: Three levels of verification (None, Quick, Full)
5. **Progress Tracking**: Real-time progress indicators during both file system creation and actual writing
6. **Media Formatting**: Format discs with quick or full format options

## Build Process

### Prerequisites
- Visual Studio 2010 or later
- Windows Framework 2.0 or higher  
- IMAPI2 SDK (required for optical drive operations)

### Building
1. Open `BurnDisk.sln` in Visual Studio
2. Ensure all project references are properly loaded 
3. Build the solution in either Debug or Release configuration

The build output will be generated in the `bin/Debug` or `bin/Release` directory.

## Key Directories and Files

```
BurnDisk/
├── BurnDisk.sln          # Visual Studio solution file
├── BurnDisk/BurnDisk.csproj  # Project file
├── BurnDisk/BurnDiskForm.cs  # Main form for UI
├── BurnDisk/BurnDiskUC.cs    # User control with core burning logic  
├── DiskItem/             # File system item implementations
│   ├── IDiskItem.cs      # Interface definition
│   ├── FileItem.cs       # File handling
│   └── DirectoryItem.cs  # Directory handling
├── Interop/              # COM interop definitions
│   ├── Imapi2Interop.cs  # IMAPI2 interfaces and events  
│   └── BurnData.cs       # Data transfer class for burn operations
└── Properties/           # Assembly info, settings, etc.
```

## Development Environment Setup

1. Install Visual Studio 2010 or later with .NET Framework 2.0 support
2. Ensure IMAPI2 is available on the system (usually included with Windows Vista and newer)
3. Open `BurnDisk.sln` in Visual Studio  
4. Build the solution to generate debug/release binaries

## Testing

To test the application:

1. Run in Debug configuration through Visual Studio 
2. Add files or folders using "Add File" or "Add Directory"
3. Select an optical drive from the dropdown
4. Click "Burn" button to start burning process

Note: The application requires appropriate permissions and may need to be run as Administrator on some systems.

## Common Development Tasks

### Adding New Media Types
1. Extend `GetMediaTypeString()` in `BurnDiskUC.cs` with new media type mappings
2. Update supported profiles in the same method if needed 

### Modifying File System Handling  
1. Edit `FileItem.cs` for file-specific logic
2. Modify `DirectoryItem.cs` for directory processing behavior

### Adding UI Elements 
1. Use Visual Studio Designer to modify forms and controls
2. Add event handlers for new functionality

## Troubleshooting  

**Issue**: "Необходимо установить IMAPI2" error message
- **Solution**: Ensure IMAPI2 is properly installed (included with Windows Vista+)

**Issue**: Cannot detect optical drives  
- **Solution**: Verify that optical drives are properly connected and recognized by the OS

**Issue**: Burn process fails during writing
- **Solution**: Check if disc is writable, verify media compatibility, ensure sufficient space