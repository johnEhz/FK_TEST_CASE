"""Read-only check: how the installed Kiro Crew resolves the pp-* agents.

Run with Kiro Crew's bundled Python (validate-orchestration.ps1 -CrewCheck does it):

    <KiroCrew>/resources/backend-dist/kirocrew-backend/python.exe -s -P crew_resolve_check.py <repo>

It calls the same resolver a Crew session uses (resolve_projected_spec) and prints,
per agent: which level won (user or project), the keys Crew keeps, the tools, the
prompt size, whether kirocrew-work is mounted, and any session-start notice.
It writes nothing.
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

AGENTS = (
    "pp-business-analyst",
    "pp-solution-architect",
    "pp-backend-engineer",
    "pp-frontend-engineer",
    "pp-qa-security",
)


def main() -> int:
    if len(sys.argv) not in (2, 3):
        print("usage: crew_resolve_check.py <repo> [<user-agents-dir>]")
        return 2
    work_dir = str(Path(sys.argv[1]).resolve())

    from kiro_crew.acp import kas_agents
    from kiro_crew.acp.harness.kas_spec_projection import resolve_projected_spec
    from kiro_crew.agent_discovery import project_agent_files
    from kiro_crew.config import paths

    # Optional second argument: a user-level agents directory to resolve against
    # instead of ~/.kiro/agents (used to test an install made into a temp folder).
    user_dir = Path(sys.argv[2]) if len(sys.argv) == 3 else paths.kiro_agents_dir()
    found = [p.name for p in project_agent_files(work_dir, operation="validate", source="cli")]
    print(json.dumps({"project_agent_files": found, "user_agents_dir": str(user_dir)}))
    failures = 0
    for agent in AGENTS:
        notices: list[str] = []
        try:
            spec, spec_dir = resolve_projected_spec(user_dir, agent, work_dir, notices)
            prompt = kas_agents.resolve_prompt(spec, agent_id=agent, agents_dir=spec_dir) or ""
        except Exception as exc:  # report and keep checking the others
            failures += 1
            print(json.dumps({"agent": agent, "error": f"{type(exc).__name__}: {exc}"}))
            continue
        level = "project" if Path(spec_dir).resolve() == (Path(work_dir) / ".kiro" / "agents").resolve() else "user"
        servers = sorted((spec.get("mcpServers") or {}).keys())
        report = {
            "agent": agent,
            "level": level,
            "kept_keys": sorted(spec.keys()),
            "tools": spec.get("tools"),
            "resources": len(spec.get("resources") or []),
            "mcp_servers": servers,
            "ledger_reporting": "kirocrew-work" in servers,
            "prompt_chars": len(prompt),
            "prompt_starts": prompt[:48].replace("\n", " "),
            "notices": notices,
        }
        if len(prompt) < 200:
            failures += 1
            report["error"] = "prompt did not resolve"
        print(json.dumps(report))
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
