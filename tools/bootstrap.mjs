#!/usr/bin/env node
// Installs the pinned, checksum-verified toolchains into .tools/ (nothing global).
// Usage: node tools/bootstrap.mjs [dotnet|zig|cmake|ninja ...]   (default: all)
// Pinned for windows-x64 (the portfolio laptops). On Linux/macOS use the system
// toolchains documented in docs/toolchain.md; the script then only reports what is found.
import { createHash } from "node:crypto";
import { createWriteStream, existsSync, mkdirSync, readFileSync, rmSync, writeFileSync, renameSync, readdirSync } from "node:fs";
import { execFileSync } from "node:child_process";
import { join, dirname } from "node:path";
import { fileURLToPath } from "node:url";
import { Readable } from "node:stream";
import { pipeline } from "node:stream/promises";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const tools = join(root, ".tools");
const dl = join(tools, "_downloads");

export const PINS = {
  dotnet: {
    version: "10.0.404",
    url: "https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.404/dotnet-sdk-10.0.404-win-x64.zip",
    algo: "sha512",
    hash: "330ddd2665b43cd2e428216a0d8ea1ac7bb19b5434fdc530e62010dc3b52823a620bf95489d628e1ed6f5122401793ee4887cca4a019122361a1231497f632ee",
    strip: false,
  },
  zig: {
    version: "0.17.1",
    url: "https://ziglang.org/download/0.17.1/zig-x86_64-windows-0.17.1.zip",
    algo: "sha256",
    hash: "b03f477a1943673e02aca0f570e8030dffd536ce1f45cbc4d3326ec31159562e",
    strip: true,
  },
  cmake: {
    version: "4.5.1",
    url: "https://github.com/Kitware/CMake/releases/download/v4.5.1/cmake-4.5.1-windows-x86_64.zip",
    algo: "sha256",
    hash: "bfe6eadb245dc8213e0d3feea316b520cb2aae92f5667ffd76059ba6b05c430c",
    strip: true,
  },
  ninja: {
    version: "1.13.2",
    url: "https://github.com/ninja-build/ninja/releases/download/v1.13.2/ninja-win.zip",
    algo: "sha256",
    hash: "07fc8261b42b20e71d1720b39068c2e14ffcee6396b76fb7a795fb460b78dc65",
    strip: false,
  },
};

async function download(url, file) {
  const res = await fetch(url, { redirect: "follow" });
  if (!res.ok) throw new Error(`download failed ${res.status} ${url}`);
  await pipeline(Readable.fromWeb(res.body), createWriteStream(file));
}

function digest(file, algo) {
  return createHash(algo).update(readFileSync(file)).digest("hex");
}

async function install(name) {
  const pin = PINS[name];
  const dest = join(tools, name);
  const stamp = join(dest, ".version");
  if (existsSync(stamp) && readFileSync(stamp, "utf8").trim() === pin.version) {
    console.log(`${name} ${pin.version}: already installed`);
    return;
  }
  if (process.platform !== "win32") {
    console.log(`${name}: pinned archive is windows-x64 only; use the system toolchain (docs/toolchain.md)`);
    return;
  }
  mkdirSync(dl, { recursive: true });
  const file = join(dl, pin.url.split("/").pop());
  if (!existsSync(file)) {
    console.log(`${name}: downloading ${pin.url}`);
    await download(pin.url, file);
  }
  const got = digest(file, pin.algo);
  if (got !== pin.hash) {
    rmSync(file, { force: true });
    throw new Error(`${name}: ${pin.algo} mismatch\n  expected ${pin.hash}\n  got      ${got}`);
  }
  rmSync(dest, { recursive: true, force: true });
  const tmp = dest + ".tmp";
  rmSync(tmp, { recursive: true, force: true });
  mkdirSync(tmp, { recursive: true });
  execFileSync(process.platform === "win32" ? join(process.env.SystemRoot || "C:\\Windows", "System32", "tar.exe") : "tar", ["-xf", file, "-C", tmp], { stdio: "inherit" });
  let src = tmp;
  if (pin.strip) {
    const entries = readdirSync(tmp);
    if (entries.length === 1) src = join(tmp, entries[0]);
  }
  renameSync(src, dest);
  rmSync(tmp, { recursive: true, force: true });
  writeFileSync(stamp, pin.version + "\n");
  console.log(`${name} ${pin.version}: installed in .tools/${name}`);
}

const wanted = process.argv.slice(2).length ? process.argv.slice(2) : Object.keys(PINS);
for (const n of wanted) {
  if (!PINS[n]) { console.error(`unknown tool ${n}`); process.exit(2); }
  await install(n);
}
