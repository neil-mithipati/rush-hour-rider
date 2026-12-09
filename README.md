# Rush Hour Rider (Unity web prototype)

Arcade eBike delivery in a turned-up Midtown Manhattan, with Times Square as the cornerstone.
This is a Unity 6 port of the browser prototype. Same city, traffic, crowds, wall riding, Flow,
nitrous, glider, swing line, garbage-truck hiding, subway, bike lanes, garage and HUD.

## Run it (Unity Hub, about 10 minutes)
1. Install Unity Hub, then Unity **6000.3 LTS** with **Web Build Support**. Unity Personal is free under $200k revenue.
   Any 6000.x editor should open it; Hub will offer to upgrade the version file.
2. Hub > Add > select this folder. Open it.
3. On first open the project sets itself up (scene, shaders, WebGL settings). If not: menu **Rush Hour Rider > 1. Set up project**.
4. Press **Play** to test in the editor.
5. **Rush Hour Rider > 2. Build WebGL** writes a playable site to `Build/WebGL`. Serve it with any static host
   (itch.io, GitHub Pages, Netlify). Opening index.html straight from disk will not work; use a local server.

## Or build on GitHub (no local install)
Push this folder to a GitHub repo. `.github/workflows/build-webgl.yml` builds with GameCI and publishes to GitHub Pages.
Add secrets `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`, and set Pages source to "GitHub Actions".
GameCI's activation guide: https://game.ci/docs/github/activation

## Art direction: flat / minimalist
Solid colour fields with a hue per face (custom `RHR/Flat` shader: warm cream tops, base-colour lit side, blue-violet shade side, ground haze on buildings),
no textures beyond a faint storey band, no cast shadows, a gradient sky and fog that fades into the horizon.
The city is softened pastel (`U.Flat` remaps every colour); cabs, the courier and Times Square stay loud.

Full rules: the Art Bible doc (https://claude.ai/artifact/G2oBKTMhhKnBJ5fXF5t5pH).

## Hosting on Vercel
Every push to main builds the game and, once the Vercel secrets exist, deploys it to production.
1. One time: unzip a build artifact, run `npx vercel --prod` in that folder. This creates the project and `.vercel/project.json`.
2. Add repo secrets `VERCEL_TOKEN` (Vercel > Account Settings > Tokens), `VERCEL_ORG_ID` and `VERCEL_PROJECT_ID` (from `.vercel/project.json`).
3. Add your domain in Vercel > Project > Settings > Domains.
`Web/vercel.json` serves the gzip-compressed game files with native browser decompression.

## Architecture
- Everything is built in code at runtime. `Game` boots itself from an empty scene.
- `City.cs` Midtown grid, buildings, sheds, Times Square billboard canyon, ticker, red steps, props.
- `World.cs` cabs, garbage trucks, buses (incl. Broadway diagonal), tourists, costumed characters, pigeons, particles.
- `Rider.cs` all riding physics, ported 1:1 from the browser build.
- `Game.cs` shift, orders, tips, chain, garage (PlayerPrefs), subway picker, OnGUI HUD and minimap.
- `CameraRig.cs` third-person chase camera with context shifts.
- The game root is mirrored on x. The browser build used right-handed Three.js math; mirroring keeps
  every formula identical and keeps the geography right (9 Av west, traffic on the right).

## Status and known gaps
- Written without a Unity editor at hand, so the first open is the first compile. Expect a few small fixes.
- Not ported yet: dollar-slice stands, touch controls.
- Art is the flat style above, still on primitive shapes. Next steps are the 5-person feel test, then art and audio.
