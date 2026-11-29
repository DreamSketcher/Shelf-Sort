#!/usr/bin/env python3
"""Syntax-check every C# file with tree-sitter (no Unity/dotnet needed).

Prints GitHub Actions error annotations for each syntax error and exits
non-zero when any file fails. Used by .github/workflows/test.yml so code
changes get a fast green/red signal even while Unity licensing is pending.
"""
import pathlib
import sys

from tree_sitter import Language, Parser
import tree_sitter_c_sharp

parser = Parser(Language(tree_sitter_c_sharp.language()))

files = sorted(pathlib.Path("Assets").rglob("*.cs"))
if not files:
    print("::error::No .cs files found under Assets/")
    sys.exit(1)

failed = 0
error_nodes = 0
for path in files:
    src = path.read_bytes()
    tree = parser.parse(src)
    problems = []

    def walk(node):
        global error_nodes
        if node.type == "ERROR" or node.is_missing:
            problems.append(node)
        for child in node.children:
            walk(child)

    walk(tree.root_node)
    if problems:
        failed += 1
        for node in problems[:5]:
            line, col = node.start_point
            snippet = (node.text or b"")[:60].decode("utf-8", "replace")
            print(
                f"::error file={path.as_posix()},line={line + 1},col={col + 1}::"
                f"syntax problem near {snippet!r}"
            )
        error_nodes += len(problems)

print(f"Scanned {len(files)} C# files: {failed} with syntax errors ({error_nodes} nodes).")
sys.exit(1 if failed else 0)
