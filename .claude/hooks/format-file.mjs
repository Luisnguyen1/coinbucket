#!/usr/bin/env node
// PostToolUse hook: formats the file Claude just edited.
//   backend  *.cs                         -> CSharpier (local dotnet tool)
//   frontend *.ts/tsx/js/jsx/css/json/md  -> Prettier (frontend/node_modules)
// Never blocks Claude: any failure is reported on stderr and the hook exits 0.
import { spawnSync } from "node:child_process";
import { existsSync, readFileSync } from "node:fs";
import path from "node:path";

const projectDir = process.env.CLAUDE_PROJECT_DIR ?? process.cwd();

let filePath;
try {
  const input = JSON.parse(readFileSync(0, "utf8"));
  filePath = input?.tool_input?.file_path;
} catch {
  process.exit(0);
}

if (!filePath || !existsSync(filePath)) process.exit(0);

const relative = path.relative(projectDir, filePath).split(path.sep).join("/");
const run = (command, args, cwd) => {
  const result = spawnSync(command, args, { cwd, stdio: ["ignore", "ignore", "pipe"], shell: process.platform === "win32" });
  if (result.status !== 0 && result.stderr?.length) {
    process.stderr.write(`format-file: ${command} failed for ${relative}: ${result.stderr.toString().slice(0, 500)}\n`);
  }
};

if (relative.startsWith("backend/") && relative.endsWith(".cs")) {
  run("dotnet", ["csharpier", "format", filePath], projectDir);
} else if (relative.startsWith("frontend/") && /\.(tsx?|jsx?|css|json|md)$/.test(relative) && !relative.includes("routeTree.gen")) {
  const frontendDir = path.join(projectDir, "frontend");
  const prettier = path.join(frontendDir, "node_modules", ".bin", process.platform === "win32" ? "prettier.cmd" : "prettier");
  if (existsSync(prettier)) run(prettier, ["--write", filePath], frontendDir);
}

process.exit(0);
