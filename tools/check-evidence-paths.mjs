// Fails when a file under evidence/ contains a local machine path (Windows drive, /Users/ or /home/).
// Evidence is published with the repo, so it must name binaries in repo-relative terms.
import { existsSync, readdirSync, readFileSync, statSync } from "node:fs";
import { join, relative, sep } from "node:path";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("..", import.meta.url));
// Windows drive (C:\ only, so URLs like http:// do not match), or a POSIX home directory.
const LOCAL = /(^|[^A-Za-z])[A-Za-z]:\\|\/Users\/|\/home\//;

function* files(dir) {
  for (const name of readdirSync(dir)) {
    const path = join(dir, name);
    if (statSync(path).isDirectory()) yield* files(path);
    else if (/\.(json|jsonl|md|txt|csv|ya?ml)$/i.test(name)) yield path;
  }
}

export function findLocalPaths(evidenceDir) {
  const hits = [];
  if (!existsSync(evidenceDir)) return hits;
  for (const path of files(evidenceDir)) {
    readFileSync(path, "utf8").split("\n").forEach((line, i) => {
      if (LOCAL.test(line)) hits.push(`${relative(root, path).split(sep).join("/")}:${i + 1}`);
    });
  }
  return hits;
}

if (process.argv[1] && fileURLToPath(import.meta.url) === process.argv[1]) {
  const hits = findLocalPaths(join(root, "evidence"));
  if (hits.length) {
    console.error(`local machine paths in evidence/:\n${hits.join("\n")}`);
    process.exit(1);
  }
  console.log("evidence/: no local machine paths");
}
