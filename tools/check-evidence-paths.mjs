// Fails when a file under evidence/ contains a local machine path (Windows drive, /Users/ or /home/).
// Evidence is published with the repo, so it must name binaries in repo-relative terms.
import { spawnSync } from "node:child_process";
import { existsSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("..", import.meta.url));
// Windows drive (C:\ only, so URLs like http:// do not match), or a POSIX home directory.
const LOCAL = /(^|[^A-Za-z])[A-Za-z]:\\|\/Users\/|\/home\//;

// Only files git tracks or would add: evidence/local is ignored scratch output and is never published.
function publishable(dir) {
  const r = spawnSync("git", ["ls-files", "-z", "--cached", "--others", "--exclude-standard", "--", dir], { cwd: root, encoding: "utf8" });
  if (r.status !== 0) throw new Error(`git ls-files failed: ${r.stderr || r.error}`);
  return r.stdout.split("\0").filter((f) => /\.(json|jsonl|md|txt|csv|ya?ml)$/i.test(f) && existsSync(join(root, f)));
}

export function findLocalPaths(dir) {
  return publishable(dir).flatMap((file) =>
    readFileSync(join(root, file), "utf8").split("\n").flatMap((line, i) => (LOCAL.test(line) ? [`${file}:${i + 1}`] : [])));
}

if (process.argv[1] && fileURLToPath(import.meta.url) === process.argv[1]) {
  const hits = findLocalPaths("evidence");
  if (hits.length) {
    console.error(`local machine paths in evidence/:\n${hits.join("\n")}`);
    process.exit(1);
  }
  console.log("evidence/: no local machine paths");
}
