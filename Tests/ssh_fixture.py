"""Loopback-only SSH fixture. It never executes OS commands."""
import json, pathlib, socket, sys, threading, time
import paramiko
root = pathlib.Path(sys.argv[1]); root.mkdir(parents=True, exist_ok=True)
key = paramiko.RSAKey.generate(2048)
client_key = paramiko.RSAKey.generate(2048)
client_key.write_private_key_file(str(root / 'client-key.pem'), password='fixture-key-pass')
listener = socket.socket(); listener.bind(('127.0.0.1', 0)); listener.listen(30)
lock = threading.Lock()
def record(kind, **data):
    with lock:
        with (root / 'events.jsonl').open('a', encoding='utf-8') as f: f.write(json.dumps(dict(kind=kind, **data)) + '\n')
class Fixture(paramiko.ServerInterface):
    user = ''
    def get_allowed_auths(self, username): return 'password,publickey'
    def check_auth_password(self, username, password):
        self.user = username; record('auth', user=username)
        return paramiko.AUTH_SUCCESSFUL if password == 'fixture-password' else paramiko.AUTH_FAILED
    def check_auth_publickey(self, username, public_key):
        self.user = username; record('keyauth', user=username)
        return paramiko.AUTH_SUCCESSFUL if public_key == client_key else paramiko.AUTH_FAILED
    def check_channel_request(self, kind, chanid): return paramiko.OPEN_SUCCEEDED if kind == 'session' else paramiko.OPEN_FAILED_ADMINISTRATIVELY_PROHIBITED
    def check_channel_exec_request(self, channel, command):
        text = command.decode(); record('command', user=self.user, command=text)
        threading.Thread(target=self.reply, args=(channel,text), daemon=True).start(); return True
    def reply(self, channel, command):
        try:
            time.sleep(.08)
            if self.user == 'slow': time.sleep(25)
            if self.user == 'disconnect' and command != 'whoami': channel.get_transport().close(); return
            if self.user == 'missing': channel.send_stderr(b'command not found'); channel.send_exit_status(127)
            elif self.user == 'denied': channel.send_stderr(b'fixture-password must never appear in application logs'); channel.send_exit_status(1)
            elif command.startswith('sudo -S'):
                data = b''
                while b'\n' not in data:
                    chunk = channel.recv(1024)
                    if not chunk: break
                    data += chunk
                record('sudo-input', valid=data == b'fixture-sudo\n')
                channel.send_exit_status(0 if data == b'fixture-sudo\n' else 1)
            else: channel.send(b'fixture-user\n'); channel.send_exit_status(0)
            channel.close()
        except Exception: pass
def handle(sock):
    transport = paramiko.Transport(sock)
    try:
        transport.add_server_key(key); transport.start_server(server=Fixture())
        while transport.is_active(): time.sleep(.05)
    except Exception: pass
    finally: transport.close()
(root / 'server.json').write_text(json.dumps({'port': listener.getsockname()[1]}), encoding='utf-8')
print('Loopback SSH fixture ready', flush=True)
while True:
    sock, address = listener.accept()
    threading.Thread(target=handle, args=(sock,), daemon=True).start()
