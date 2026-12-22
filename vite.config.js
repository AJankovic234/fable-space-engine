import { readdirSync } from "node:fs";
import { join, relative } from "node:path";
import { defineConfig, normalizePath } from "vite";

// Vite copies public/ verbatim, including ignored files. Keep this list in sync
// with the Docker build context and reject links to files outside the project.
const publicFiles = new Set([
  "favicon.svg", "intro-film.js", "pilot-profile.js",
  "token-info.css", "token-info.js", "token-info.json",
]);

function checkPublicFiles(root) {
  for (const entry of readdirSync(root, { recursive: true, withFileTypes: true })) {
    const file = normalizePath(relative(root, join(entry.parentPath, entry.name)));
    const media = /^assets\/(?!\.)(?!.*\/\.).+\.(glb|jpg|mp3|mp4|ogg|png|svg|wav|webp)$/.test(file);
    if (entry.isDirectory() || (entry.isFile() && (publicFiles.has(file) || media))) continue;
    throw new Error(`Unerwartete Datei in public/: ${file}`);
  }
}

// Fable schreibt das kompilierte JavaScript nach ./build; index.html bindet
// /build/Main.js ein. Vite liefert es im Dev-Modus aus und buendelt es fuer dist/.
export default defineConfig({
  clearScreen: false,
  envDir: false,
  plugins: [{
    name: "check-public-files",
    configResolved(config) {
      checkPublicFiles(config.publicDir);
    },
  }],
  server: {
    port: 5180,
    strictPort: true,
    fs: {
      // This option replaces Vite's default list.
      deny: [
        ".env*", "*.env", "*.{crt,pem,key,p12,pfx,cer,der,p8,jks,secret}",
        ".npmrc", ".yarnrc.yml", ".netrc", ".git-credentials",
        "*.{md,mdx,markdown,log,bak,db,sqlite}", "credentials.*", "secrets.*",
        "**/{.git,.claude,.codex,.gemini,.agenten-tracker,.tmp,.playwright-mcp,.ssh,.aws}/**",
      ],
    },
    watch: {
      // F#-Quellen und .NET-Zwischenstaende beobachtet Fable selbst.
      ignored: ["**/*.fs", "**/*.fsproj", "**/bin/**", "**/obj/**"],
    },
  },
  preview: {
    port: 4180,
    strictPort: true,
  },
  build: {
    outDir: "dist",
    emptyOutDir: true,
    target: "es2022",
    sourcemap: false,
  },
});
