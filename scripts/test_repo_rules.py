import os
import subprocess

PROJECT_FOLDER = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def files_git_sees():
    listing = subprocess.run(
        ["git", "ls-files", "--cached", "--others", "--exclude-standard"],
        cwd=PROJECT_FOLDER,
        capture_output=True,
        text=True,
        check=True,
    )
    return [path for path in listing.stdout.splitlines() if os.path.exists(os.path.join(PROJECT_FOLDER, path))]


ALLOWED_MARKDOWN_FILES = {
    "AGENTS.md",
    "docs/overseer/ARCHITECTURE.md",
    "docs/overseer/CAPABILITIES.md",
    "docs/overseer/VISION.md",
}


def test_markdown_files_are_on_the_allowlist():
    unexpected_markdown_files = [
        path for path in files_git_sees() if path.lower().endswith(".md") and path not in ALLOWED_MARKDOWN_FILES
    ]
    assert unexpected_markdown_files == [], "Unexpected Markdown files: " + ", ".join(unexpected_markdown_files)
