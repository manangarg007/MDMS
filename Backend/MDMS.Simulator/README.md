# MDMS live reading simulator

Start PostgreSQL and run the API once in Development so it applies migrations and seeds active meters. Keep PostgreSQL running and use the same database connection as the API. Keep the API running if you want to watch readings in React. The simulator connects directly to PostgreSQL.

From the repository root in PowerShell:

```powershell
$env:ConnectionStrings__DefaultConnection = "<same PostgreSQL connection string as API>"
dotnet run --project Backend/MDMS.Simulator
```

The simulator waits a random 10–30 seconds between ticks. Normal readings follow an India-local daily load curve. Each tick has independent chances of a spike (2%) and a gap (3%), each targeting one active meter. A forced spike exceeds the meter zone’s current high-consumption threshold when available. The simulator writes UTC timestamps and identifies its rows with the source `LiveSimulation`.

Use an active meter’s GUID for either demo flag:

```powershell
dotnet run --project Backend/MDMS.Simulator -- --interval-min 10 --interval-max 15 --spike-meter <meter-guid> --silence-meter <other-meter-guid>
```

| Flag | Environment variable | Effect |
| --- | --- | --- |
| `--interval-min` | `Simulator__IntervalMinSeconds` | Minimum delay in seconds |
| `--interval-max` | `Simulator__IntervalMaxSeconds` | Maximum delay in seconds |
| `--spike-meter` | `Simulator__SpikeMeter` | Force a spike for this active meter on every tick |
| `--silence-meter` | `Simulator__SilenceMeter` | Skip this active meter on every tick |

Set the same options under `Simulator` in `appsettings.json`. Use interval bounds between 10 and 30 seconds, with the minimum strictly below the maximum. Processing time counts toward the next interval, and ticks run sequentially. When both demo flags are set, use different meter IDs. Press **Ctrl+C** to stop.
