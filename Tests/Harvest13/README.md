# Offline harvest checks

Run from the repository root in an isolated development copy. The checks use .NET 10, Python 3.11+, NumPy, Pillow and Node.js. These tools are only used during development. No game or SPT process is involved.

```powershell
$qa = Join-Path $env:TEMP ("harvest-" + [guid]::NewGuid())
$env:DOTNET_PROCESSOR_COUNT = '1'
$env:OPENBLAS_NUM_THREADS = '1'
$env:OMP_NUM_THREADS = '1'
python -B Tests/Harvest13/isolate.py "$qa/Contracts"
dotnet run --project "$qa/Contracts/Contracts.csproj" -c Release -- "$qa/Bites"
dotnet run --project Greenhouse-Baker/Baker.csproj -c Release -- "$qa/Models"
python -B Tests/Harvest13/review.py "$qa/Models" "$qa/Angles"
python -B Tests/Harvest13/containers.py "$qa/Models" "$qa/Angles"
python -B Tests/Harvest13/fit.py "$qa/Models" "$qa/Angles" "$qa/Bites"
```

- `isolate.py` copies slices of the actual menu, catalog and production code into a small executable with substitute data types. The tests cover plot eligibility, costs, growing time, harvest previews and outputs, propagation, recipe IDs and grade substitution. Serialized examples are synthetic. The spoon export uses System.Numerics.
- `review.py` reads baked GLBs and packaged archive entries. It uses a CPU renderer with back-face culling and simplified lighting. Each row has eight views. Inspect column five for the underside of bowls, trays and berry boxes. The small close-ups in `07-detail` select only part of a larger mesh. Check the corresponding `05` sheet for a complete plot.
- `containers.py` checks for open edges after welding coincident positions and tests the serving triangles against the vessel shell. The mesh partitions follow the packing order in Harvest13.ghp. Recheck their ranges when changing topology. Handles are separate from the shell.
- `fit.py` samples clearances against known lamp and hose positions, checks both tiers at H1 and reviews the spoon meshes. Update those coordinates when changing layout geometry.

Both room layouts, native ingredient handover, stash delivery, old profiles, animated hands, scene transitions, performance and in-game lighting still require a separate game session with test profiles.
