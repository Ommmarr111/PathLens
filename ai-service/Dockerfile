# PathLens AI Analysis Service image (AI-4).
# Build context: the repository root, because the service reuses scripts/ai_contracts.py and the
# schemas of contracts/ai:  docker build -f ai-service/Dockerfile .
# Dockerfile.dockerignore lets only the files below into the build.

FROM python:3.13.18-alpine3.25
WORKDIR /app
ENV PYTHONDONTWRITEBYTECODE=1 PYTHONUNBUFFERED=1

COPY ai-service/requirements.txt ai-service/
RUN pip install --no-cache-dir --only-binary=:all: -r ai-service/requirements.txt

# Same folders as in the repository. Schemas only: the scenario catalogue and the examples stay out (no ground truth).
COPY contracts/ai/*.schema.json contracts/ai/
COPY scripts/ai_contracts.py scripts/
COPY ai-service/prompts/ ai-service/prompts/
COPY ai-service/pathlens_ai/ ai-service/pathlens_ai/

RUN adduser -D -H app
USER app
WORKDIR /app/ai-service
EXPOSE 8000

HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
  CMD wget -q -O /dev/null http://127.0.0.1:8000/health || exit 1

ENTRYPOINT ["python", "-m", "pathlens_ai"]
