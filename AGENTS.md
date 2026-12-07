# 百变桌宠 (`desk-pet-hub`) — Agent Entry Point

Single sources of truth:
- WPF project & embedded assets: `DeskPetHub.csproj`, `Models/PetModels.cs`, `Rendering/SpriteBank.cs`
- Assets: 51 full-body `512x512` RGBA PNGs (`Assets/Sprites/`), 12 circular `128x128` RGBA PNGs (`Assets/Avatars/`), `Assets/app.ico`, `Assets/app_icon.png`

Verify before finishing:
```powershell
python -m tools.repo_policy.check --strict-docs
python -m unittest discover -s tests -v
dotnet build DeskPetHub.csproj -c Release
```

Non-negotiable guards:
- **Private repo**: contains custom likenesses of friends (`lyx`/`gyn`/`msy`). Keep the GitHub repo **Private** and preserve the privacy notice in `README.md`.
- Do not commit `bin/`, `obj/`, `dist/`, `dist-standalone/`, `.exe`/`.dll` build outputs, or secrets.
- Every character sprite and avatar loaded by `SpriteBank.cs` must exist on disk with valid RGBA PNG dimensions.
