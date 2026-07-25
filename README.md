# Concurrent Spreadsheet

[![Build](https://github.com/KulmanD/concurrent-spreadsheet/actions/workflows/build.yml/badge.svg)](https://github.com/KulmanD/concurrent-spreadsheet/actions/workflows/build.yml)

A thread-safe, in-memory spreadsheet engine and multithreaded workload simulator built with C# and .NET 8. The project explores practical synchronization strategies for shared mutable state, including fine-grained cell locking, structure-level reader/writer coordination, bounded search concurrency, and deterministic lock ordering.

## Overview

`SharableSpreadSheet` exposes spreadsheet operations that can be called concurrently by multiple users. Individual cells are protected by mutexes, while structural operations such as adding rows or columns use a `ReaderWriterLockSlim` to coordinate safely with reads and writes. A console simulator creates concurrent workers and exercises the API with randomized operations.

The repository also retains alternative synchronization experiments and an early desktop UI prototype to show the project's development path. The working, portfolio-ready component is the console-based concurrency engine.

## Features

- Thread-safe cell reads and writes
- Case-sensitive and case-insensitive search operations
- Search across the full sheet, one row, one column, or a range
- Parallel full-sheet search with atomic result selection
- Configurable limit on concurrent searches
- Row and column exchange operations
- Dynamic row and column insertion
- Find-all and replace-all operations
- CSV save and load support
- Multithreaded randomized workload simulation
- Ordered lock acquisition and reverse-order release to reduce deadlock risk

## Architecture and Project Structure

| Path | Responsibility |
| --- | --- |
| `Threads and Synchronization/SharableSpreadSheet.cs` | Primary thread-safe spreadsheet implementation and public API |
| `Threads and Synchronization/Simulator.cs` | Console entry point and concurrent workload generator |
| `Threads and Synchronization/Mutex_semphore.cs` | Alternative implementation based on mutexes and a semaphore |
| `Threads and Synchronization/MySemaphore.cs` | Educational counting-semaphore implementation using `Monitor` |
| `Threads and Synchronization/SharableSpreadSheetConcurrencyTests.cs` | Archived, commented experimental test harness |
| `SpreadSheetApp/` | Early WinForms UI prototype; incomplete and not part of the supported build path |

### Synchronization Model

The primary implementation combines several levels of coordination:

1. A `ReaderWriterLockSlim` protects spreadsheet dimensions and structural changes.
2. A mutex per cell allows unrelated cell operations to proceed independently.
3. A semaphore optionally limits the number of simultaneous search operations.
4. Multi-cell operations acquire locks in a stable coordinate order and release them in reverse order.
5. `Volatile` and `Interlocked` operations provide visibility and atomic result publication where required.

This design demonstrates the trade-off between fine-grained concurrency and the additional coordination required for operations that affect the whole data structure.

## Technologies

- C#
- .NET 8
- Task Parallel Library (`Task`, `Parallel.For`)
- Threading primitives: `Mutex`, `Semaphore`, `Monitor`, and `ReaderWriterLockSlim`
- Atomic and memory-visibility operations: `Interlocked` and `Volatile`
- CSV file persistence
- JetBrains Rider / .NET CLI

## Skills and Knowledge Demonstrated

- Concurrent programming and shared-state protection
- Critical-section design and synchronization granularity
- Deadlock prevention through consistent lock ordering
- Reader/writer coordination for mutable data structures
- Thread throttling with semaphores
- Parallel search and atomic coordination
- Defensive lock release with `try`/`finally`
- API validation and exception handling
- Multithreaded workload simulation
- File I/O and basic persistence
- Evaluation of alternative synchronization approaches

## Getting Started

### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- macOS, Linux, or Windows for the console project

### Clone and Build

```bash
git clone https://github.com/KulmanD/concurrent-spreadsheet.git
cd concurrent-spreadsheet
dotnet build "Threads and Synchronization/Threads and Synchronization.csproj" --configuration Release
```

The full solution includes an incomplete Windows desktop prototype. Build the core project directly with the command above.

### Run the Simulator

```bash
dotnet run \
  --project "Threads and Synchronization/Threads and Synchronization.csproj" \
  --configuration Release \
  -- 10 10 4 25 10
```

Arguments are positional:

| Argument | Description |
| --- | --- |
| `rows` | Initial number of rows |
| `cols` | Initial number of columns |
| `nThreads` | Number of concurrent simulated users |
| `nOperations` | Operations performed by each user |
| `msSleep` | Delay in milliseconds between operations |

Example output:

```text
[Simulator] created spreadsheet 10x10, 4 users, 25 ops/thread, sleep: 10ms.
User [0]: setCell(2,4,"hello")
User [2]: searchString("years") => found at [3,5]
User [1]: exchangeRows(1,7)
--[Simulator]-- all user threads completed successfully.
```

## Current Limitations

- The core project builds successfully but currently reports nullable-reference warnings.
- The `SpreadSheetApp` WinForms prototype is incomplete and does not build as part of the solution.
- The concurrency test harness is archived as commented source rather than an automated test project.
- CSV persistence is intentionally basic and does not fully support quoted fields, embedded commas, or embedded newlines.
- Synchronization objects are not yet exposed through a disposal lifecycle.
- The project is an educational concurrency exercise and has not been hardened for production workloads.

## Future Improvements

- Add an automated xUnit test project with repeatable stress and race-condition tests
- Resolve nullable-reference warnings and strengthen input validation
- Extract the spreadsheet engine into a reusable class library
- Replace basic CSV parsing with standards-compliant serialization
- Add cancellation, deterministic random seeds, and performance metrics to the simulator
- Consolidate or remove legacy synchronization experiments
- Complete the desktop UI or move it to a separate repository
- Add a short terminal recording demonstrating concurrent operations

## Portfolio Context

This project demonstrates hands-on understanding of operating-system and application-level concurrency concepts. It translates synchronization theory into a concrete shared data structure, compares multiple coordination mechanisms, and uses a simulator to exercise behavior under concurrent access.
