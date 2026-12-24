import uvicorn

from .logs import LOG_CONFIG

if __name__ == "__main__":
    # In a container: every interface of the container, on the management network only (compose.yaml).
    uvicorn.run("pathlens_ai.app:app", host="0.0.0.0", port=8000, log_config=LOG_CONFIG, access_log=False)
