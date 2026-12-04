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


ALLOWED_MARKDOWN_FILES = ["AGENTS.md"]


def test_the_repo_holds_no_markdown_files_except_agents_md():
    markdown_files = [
        path for path in files_git_sees() if path.lower().endswith(".md") and path not in ALLOWED_MARKDOWN_FILES
    ]
    assert markdown_files == [], (
        "Connor's rule: the only markdown file allowed is AGENTS.md at the repo root. The pawn prompt "
        "lives in mods/ColonyAgents/Source/ColonyAgents.Core/Prompts.cs. Put plans, notes and results in chat "
        "or in the commit message, then delete: " + ", ".join(markdown_files)
    )
