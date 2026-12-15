"""One-time local helper: exchange a DonationAlerts OAuth code for an access token.

Register an application at https://www.donationalerts.com/application/clients with
redirect URI http://localhost:8765/callback, then run this script and approve access
in the browser. The token is printed once and never written to disk.
"""

import argparse
import json
import threading
import webbrowser
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlencode, urlsplit
from urllib.request import Request, urlopen

REDIRECT_URI = "http://localhost:8765/callback"
AUTHORIZE_URL = "https://www.donationalerts.com/oauth/authorize"
TOKEN_URL = "https://www.donationalerts.com/oauth/token"
USER_URL = "https://www.donationalerts.com/api/v1/user/oauth"
SCOPES = "oauth-donation-index oauth-user-show"


class CallbackHandler(BaseHTTPRequestHandler):
    code = None
    received = threading.Event()

    def do_GET(self):
        query = parse_qs(urlsplit(self.path).query)
        if urlsplit(self.path).path == "/callback" and "code" in query:
            CallbackHandler.code = query["code"][0]
            body = "<html><body>Done. You can close this tab.</body></html>"
            self.send_response(200)
            self.send_header("Content-Type", "text/html; charset=utf-8")
            self.end_headers()
            self.wfile.write(body.encode("utf-8"))
            CallbackHandler.received.set()
        else:
            self.send_response(404)
            self.end_headers()

    def log_message(self, *args):
        pass


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--client-id", required=True)
    parser.add_argument("--client-secret", required=True)
    args = parser.parse_args()

    server = ThreadingHTTPServer(("127.0.0.1", 8765), CallbackHandler)
    thread = threading.Thread(target=server.serve_forever, daemon=True)
    thread.start()
    authorize = f"{AUTHORIZE_URL}?" + urlencode({
        "client_id": args.client_id,
        "redirect_uri": REDIRECT_URI,
        "response_type": "code",
        "scope": SCOPES,
    })
    print(f"Open this URL and approve access:\n{authorize}\n")
    webbrowser.open(authorize)
    if not CallbackHandler.received.wait(300):
        print("No authorization code received within 5 minutes.")
        server.shutdown()
        return 1
    server.shutdown()

    token_request = Request(TOKEN_URL, data=urlencode({
        "grant_type": "authorization_code",
        "client_id": args.client_id,
        "client_secret": args.client_secret,
        "redirect_uri": REDIRECT_URI,
        "code": CallbackHandler.code,
    }).encode("utf-8"), headers={"Content-Type": "application/x-www-form-urlencoded"})
    with urlopen(token_request, timeout=30) as response:
        token = json.loads(response.read())["access_token"]
    with urlopen(Request(USER_URL, headers={"Authorization": f"Bearer {token}"}), timeout=30) as response:
        code = json.loads(response.read())["data"]["code"]
    print(f"Public donate page: https://www.donationalerts.com/r/{code}")
    print(f"Access token (store as the DONATIONALERTS_TOKEN repository secret):\n{token}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
