# Contracts

- `openapi.yaml`: PathLens API contract, version 1.0.
- `openapi-v1.1-draft.yaml`: Phase 2 contract draft (v1.1, BE-10). The front-end client, the mock and the contract tests use it (FE-10); it replaces `openapi.yaml` in its own change (D-055).
- `span-attributes.md`: span kinds, attributes and the SQL comment format (written in T-08).
- `ai/`: Phase 2 AI contracts (AI-1, AI-3).

To change the API contract, open a PR with the `contract-change` label. The back-end lead approves it, and CI regenerates the client and reruns the contract tests.
