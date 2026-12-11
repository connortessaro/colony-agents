import argparse
import json
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

KEEP_GOING_REPLY = {
    "choices": [
        {
            "finish_reason": "tool_calls",
            "message": {
                "role": "assistant",
                "tool_calls": [
                    {
                        "id": "call_fake",
                        "type": "function",
                        "function": {"name": "keep_going", "arguments": json.dumps({"thought": "I keep at my work."})},
                    }
                ],
            },
        }
    ],
    "usage": {"prompt_tokens": 100, "completion_tokens": 10},
}
REFUSED_KEY_REPLY = {"error": {"message": "the fake model refuses this key", "type": "invalid_api_key"}}


class FakeModel:
    """A local stand-in for an OpenAI chat completions service. Checks change its behavior while it runs."""

    def __init__(self):
        self.status_to_answer = 200
        self.seconds_before_answer = 0.0
        self.requests_received = 0
        self.lock = threading.Lock()
        self.server = None

    def answer(self):
        with self.lock:
            self.requests_received += 1
            status, delay = self.status_to_answer, self.seconds_before_answer
        if delay > 0:
            time.sleep(delay)
        return status, KEEP_GOING_REPLY if status == 200 else REFUSED_KEY_REPLY

    def start(self, port=0):
        fake = self

        class Handler(BaseHTTPRequestHandler):
            def do_POST(self):
                self.rfile.read(int(self.headers.get("Content-Length", 0)))
                if not self.path.endswith("/chat/completions"):
                    self.send_error(404)
                    return
                status, reply = fake.answer()
                body = json.dumps(reply).encode()
                self.send_response(status)
                self.send_header("Content-Type", "application/json")
                self.send_header("Content-Length", str(len(body)))
                self.end_headers()
                self.wfile.write(body)

            def log_message(self, *_):
                pass

        self.server = ThreadingHTTPServer(("127.0.0.1", port), Handler)
        threading.Thread(target=self.server.serve_forever, daemon=True).start()
        return self

    @property
    def base_url(self):
        if self.server is None:
            raise RuntimeError("the fake model is not started")
        return f"http://127.0.0.1:{self.server.server_address[1]}/v1"

    def model_file_text(self):
        return f"baseUrl={self.base_url}\napiKey=fake-key\nmodel=fake-model\n"

    def stop(self):
        if self.server:
            self.server.shutdown()
            self.server.server_close()


def main():
    parser = argparse.ArgumentParser(description="Serve a fake chat completions model that always answers keep_going.")
    parser.add_argument("--port", type=int, default=8790)
    parser.add_argument("--status", type=int, default=200, help="HTTP status to answer, e.g. 401 for a refused key")
    parser.add_argument("--delay", type=float, default=0.0, help="seconds to wait before each answer")
    arguments = parser.parse_args()
    fake = FakeModel()
    fake.status_to_answer, fake.seconds_before_answer = arguments.status, arguments.delay
    fake.start(arguments.port)
    print(f"fake model at {fake.base_url}, answering HTTP {arguments.status}", flush=True)
    try:
        while True:
            time.sleep(3600)
    except KeyboardInterrupt:
        fake.stop()


if __name__ == "__main__":
    main()
