# Concurrent Spreadsheet

[![Build and test](https://github.com/KulmanD/concurrent-spreadsheet/actions/workflows/build.yml/badge.svg)](https://github.com/KulmanD/concurrent-spreadsheet/actions/workflows/build.yml)

A thread-safe, in-memory spreadsheet engine with a concurrent workload simulator and a Windows Forms desktop interface. This collaborative academic project applies operating-system synchronization concepts to a shared mutable data structure using C# and .NET 8.

## Overview

`SharableSpreadSheet` supports cell, search, replacement, structural, and persistence operations that may be called by multiple users. Cell-level mutexes allow unrelated cells to be accessed independently. A structure-level `ReaderWriterLockSlim` keeps dimensions stable while rows or columns change, and an optional semaphore limits simultaneous searches.

The repository provides three ways to explore the implementation:

- The spreadsheet engine and its existing public API
- A randomized console simulator that runs concurrent users
- A Windows Forms grid for editing, applying, saving, and loading spreadsheet data

## Features

- Thread-safe cell reads and writes
- Full-sheet, row, column, and bounded-range searches
- Configurable limit on simultaneous search operations
- Row and column exchange
- Dynamic row and column insertion
- Case-sensitive or case-insensitive find-all and replace-all operations
- Basic CSV save and load
- Concurrent randomized workload simulation
- Windows desktop grid with Apply, Save, and Load workflows
- Automated API, persistence, validation, and bounded concurrency tests
- Ubuntu and Windows continuous integration

## Architecture and project structure

| Path | Responsibility |
| --- | --- |
| `Threads and Synchronization/SharableSpreadSheet.cs` | Thread-safe spreadsheet engine and public API |
| `Threads and Synchronization/Simulator.cs` | Console entry point and randomized concurrent workload |
| `Threads and Synchronization/MySemaphore.cs` | Non-production educational semaphore example, excluded from the application build |
| `SpreadSheetApp/` | Windows Forms interface; links to the shared engine source instead of maintaining a duplicate |
| `ConcurrentSpreadsheet.Tests/` | xUnit functional and bounded concurrency tests |
| `.github/workflows/build.yml` | Ubuntu and Windows build, test, and smoke-test pipeline |

### Synchronization model

1. A `ReaderWriterLockSlim` coordinates structural changes with operations that depend on the current dimensions.
2. Each cell owns a mutex, allowing fine-grained access to separate cells.
3. An optional semaphore bounds concurrent searches when a positive user limit is supplied.
4. Multi-cell operations acquire locks in coordinate order and release them in reverse order. Partial acquisition is rolled back if a later lock times out.
5. `Interlocked` publishes the first parallel search result atomically, while `Volatile` is used for cell visibility.

This design keeps the original synchronization architecture while showing the trade-offs between fine-grained concurrency and safe whole-structure operations.

## Technologies

- C# and .NET 8
- Windows Forms
- xUnit and .NET Test SDK
- Task Parallel Library (`Task`, `Parallel.For`)
- `Mutex`, `Semaphore`, and `ReaderWriterLockSlim`
- `Interlocked` and `Volatile`
- GitHub Actions on Ubuntu and Windows
- Basic file I/O and CSV persistence

## Skills and knowledge demonstrated

- Concurrent programming and shared-state protection
- Critical-section design and synchronization granularity
- Deadlock prevention through deterministic lock ordering
- Lock cleanup and failure-safe resource handling
- Reader/writer coordination for mutable data structures
- Search throttling with semaphores
- Parallel search and atomic result publication
- Defensive validation and nullable-reference handling
- Automated functional and bounded concurrency testing
- Cross-platform console development and Windows desktop development
- Continuous integration and portfolio-oriented repository maintenance

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Windows 10 or 11 to run the Windows Forms interface
- macOS, Linux, or Windows to build and run the engine, simulator, and tests

## Build and test

Clone the repository:

```bash
git clone https://github.com/KulmanD/concurrent-spreadsheet.git
cd concurrent-spreadsheet
```

Build the cross-platform engine and simulator:

```bash
dotnet build "Threads and Synchronization/Threads and Synchronization.csproj" --configuration Release
```

Run the test suite:

```bash
dotnet test "ConcurrentSpreadsheet.Tests/ConcurrentSpreadsheet.Tests.csproj" --configuration Release
```

On Windows, build the complete solution, including the desktop interface:

```powershell
dotnet build "Threads and Synchronization.sln" --configuration Release
```

## Run the simulator

```bash
dotnet run \
  --project "Threads and Synchronization/Threads and Synchronization.csproj" \
  --configuration Release \
  -- 10 10 4 25 10
```

The five positional arguments are:

| Argument | Requirement | Description |
| --- | --- | --- |
| `rows` | Positive integer | Initial row count |
| `cols` | Positive integer | Initial column count |
| `nThreads` | Positive integer | Number of concurrent simulated users |
| `nOperations` | Non-negative integer | Operations performed by each user |
| `msSleep` | Non-negative integer | Delay between operations in milliseconds |

Invalid arguments produce a clear usage message and a non-zero exit code.

## Run the Windows interface

On Windows:

```powershell
dotnet run --project "SpreadSheetApp/SpreadSheetApp.csproj" --configuration Release
```

Edit values directly in the grid, select **Apply changes** to update the in-memory spreadsheet, and use **Save** or **Load** for CSV files. Saving also applies current grid edits first.

### Screenshot

A cropped application-only screenshot will be added after the final Windows 11 manual verification. No desktop, account name, local path, or other private information should be visible in the image.

## Tests

The xUnit suite covers:

- Construction, empty-cell initialization, get/set, and invalid inputs
- Size reads, row/column insertion, and row/column exchange
- Full, row, column, and range searches
- Find-all, replace-all, and case-sensitivity behavior
- Basic CSV save/load and malformed file handling
- Same-cell and disjoint-cell access
- Simultaneous bounded searches
- Structural updates alongside size reads
- Repeated mixed operations with bounded completion times
- Cleanup of locks already acquired when a later multi-cell lock times out

## Limitations

- CSV support is intentionally basic. Commas, quotes, and embedded newlines inside cell values are not escaped or parsed as standard CSV fields.
- Data is stored in memory; there is no database, autosave, or recovery log.
- The graphical interface is Windows-only.
- The spreadsheet does not evaluate formulas or provide formatting, sorting, or workbook features.
- Mutex acquisition uses a fixed timeout and does not expose cancellation.
- The project is an educational concurrency exercise rather than a production spreadsheet application.

## Future improvements

- Replace the basic CSV implementation with standards-compliant serialization
- Add cancellation and configurable lock timeouts
- Add deterministic simulator seeds and performance metrics
- Extract the engine into a reusable class library while preserving a compatibility layer
- Add formula evaluation and richer desktop editing features
- Benchmark alternative synchronization strategies under repeatable workloads
- Expand stress testing across longer-running and higher-contention scenarios

## Portfolio context

This project demonstrates how synchronization theory can be applied to a concrete shared data structure. It highlights fine-grained locking, reader/writer coordination, bounded concurrency, deadlock avoidance, failure-safe cleanup, validation, desktop integration, automated testing, and cross-platform CI.
