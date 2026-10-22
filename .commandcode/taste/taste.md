# Taste

## Communication
- Communicates in Chinese; respond in Chinese by default. Confidence: 0.6
- Asks terse follow-ups like "修复了吗" after a change lands — wants an actual execution-based confirmation (run the build/deploy path, simulate the failure case) plus an explicit statement of what could NOT be verified, not just a description of the edits. Confidence: 0.5

## Deployment & Release Workflow
- Production data must survive releases: the deployment/release pipeline must never package, overwrite, or replace the live database (and its related files); the server-side DB is preserved across versions. Confidence: 0.7
- Prefers release correctness enforced in the pipeline itself (build/publish excludes data dirs, workflow + installer hard-fail on forbidden files, regression test) rather than relying on documentation or manual care. Confidence: 0.55
