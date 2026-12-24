# Contracts

- `openapi.yaml`: PathLens API contract, version 1.1 (D-085). The front-end client, the mock and the contract tests use it.
- `span-attributes.md`: span kinds, attributes and the SQL comment format (written in T-08).
- `ai/`: Phase 2 AI contracts (AI-1, AI-3).

To change the API contract, open a PR with the `contract-change` label. The back-end lead approves it, and CI regenerates the client and reruns the contract tests.
