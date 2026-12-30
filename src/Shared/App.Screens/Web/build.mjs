// Makes the React pages: types from the description of the API, the type check, then a few files that a browser can read.
// The usual build calls it: node build.mjs TARGET-FOLDER

import { spawnSync } from "node:child_process";
import { copyFileSync, existsSync, mkdirSync, readFileSync, statSync, utimesSync, writeFileSync } from "node:fs";
import { dirname, join, relative, resolve, sep } from "node:path";
import { fileURLToPath } from "node:url";
import { describe } from "./describe.mjs";

const web = dirname(fileURLToPath(import.meta.url));
const pages = resolve(web, "../Pages");
const target = resolve(process.argv[2] ?? join(web, "../../../../artifacts/web/try"));

const [major, minor] = process.versions.node.split(".").map(Number);
if (!(major >= 24 || (major === 22 && minor >= 12))) stop(`Node.js ${process.versions.node} is too old. Install version 24 or later from https://nodejs.org`);

installPackages();
describeApi();
run("The React pages have type errors.", process.execPath, [join(web, "node_modules/typescript/bin/tsc"), "--project", web, "--pretty", "false"]);
await makeFiles();

function stop(message) {
  // MSBuild shows a line like this as an error of its own.
  console.error(`build.mjs : error REACT : ${message}`);
  process.exit(1);
}

function run(problem, command, args, options = {}) {
  const { status, error } = spawnSync(command, args, { cwd: web, stdio: "inherit", ...options });
  if (status !== 0) stop(error ? `${problem} ${error.message}` : problem);
}

// Exactly the versions of package-lock.json, and only when they changed. Packages may not run anything while they are installed.
function installPackages() {
  const lock = join(web, "package-lock.json");
  const installed = join(web, "node_modules/.package-lock.json");
  if (existsSync(installed) && statSync(installed).mtimeMs >= statSync(lock).mtimeMs) return;
  run("The packages for the React pages could not be downloaded. The first build needs the internet.", "npm ci --ignore-scripts --no-audit --no-fund --loglevel=error", [], { shell: true });
  utimesSync(installed, new Date(), new Date());
}

function describeApi() {
  const file = join(web, "generated/engine.d.ts");
  const text = describe(JSON.parse(readFileSync(resolve(web, "../../../../docs/api/v1.json"), "utf8")));
  if (existsSync(file) && readFileSync(file, "utf8") === text) return;
  mkdirSync(dirname(file), { recursive: true });
  writeFileSync(file, text);
}

async function makeFiles() {
  const { build } = await import("vite");

  // The other pages use these files too. A second copy would have a session and a language of its own.
  const shared = {
    name: "shared-with-the-other-pages",
    enforce: "pre",
    resolveId(source, importer) {
      if (!importer || !source.endsWith(".js") || !source.startsWith(".")) return null;
      const file = resolve(dirname(importer), source);
      return file.startsWith(pages + sep) ? { id: `/screens/${relative(pages, file).split(sep).join("/")}`, external: "absolute" } : null;
    },
  };
  await build({
    configFile: false,
    root: web,
    logLevel: "warn",
    plugins: [shared],
    build: {
      outDir: target,
      emptyOutDir: true,
      target: "es2023",
      modulePreload: false,
      rolldownOptions: {
        input: { application: join(web, "src/application.tsx"), owner: join(web, "src/owner.tsx"), settings: join(web, "src/settings.tsx") },
        preserveEntrySignatures: "strict",
        output: {
          format: "es",
          entryFileNames: "[name].js",
          chunkFileNames: "[name].js",
          codeSplitting: { groups: [{ name: "library", test: /node_modules/ }, { name: "shared", test: /src[\\/](shared|frame)/ }] },
        },
      },
    },
  });
  copyFileSync(join(web, "node_modules/react/LICENSE"), join(target, "LICENSE.txt"));
}
