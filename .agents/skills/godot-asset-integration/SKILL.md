---
name: godot-asset-integration
description: Validate a vehicle import, mount transforms, LOD or fallback for the Godot presentation.
---

# Godot Asset Integration

Read docs/v2/25-ASSET-PRODUCTION-PIPELINE.md. Stage original review assets via scripts/review-vehicle.sh. For third-party files confirm licensing and inspect in isolation before adapting the review contract. Check named pivots, dimensions and both muzzle transforms. Keep collision, selection bounds and tick logic unchanged.

For approved runtime changes route assets through the existing visual registry, verify missing-asset fallback and every detail tier. Run dotnet build -c Release, dotnet test -c Release and scripts/validate-godot.sh. Distinguish review-import success from gameplay validation.
