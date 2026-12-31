"""What the check of signatures must notice, and what a version for customers must have."""

import os
import shutil
import struct
import subprocess
import tempfile
import unittest
from contextlib import contextmanager
from http.server import BaseHTTPRequestHandler, HTTPServer
from pathlib import Path
from threading import Thread

import check_signatures

ROOT = check_signatures.ROOT


def small_program():
    """A Windows program that does nothing, small enough to be signed in a moment."""
    head = b"MZ".ljust(0x3C, b"\0") + struct.pack("<I", 0x40)
    coff = b"PE\0\0" + struct.pack("<HHIIIHH", 0x8664, 1, 0, 0, 0, 240, 0x22)
    optional = struct.pack("<HBBIIIIIQIIHHHHHHIIIIHHQQQQII", 0x20B, 14, 0, 512, 0, 0, 0x1000, 0x1000, 0x140000000, 0x1000, 512, 6, 0, 0, 0, 6, 0, 0, 0x2000, 512, 0, 3, 0, 0x100000, 0x1000, 0x100000, 0x1000, 0, 16)
    section = b".text\0\0\0" + struct.pack("<IIIIIIHHI", 1, 0x1000, 512, 512, 0, 0, 0, 0, 0x60000020)
    return (head + coff + optional + bytes(128) + section).ljust(512, b"\0") + b"\xC3".ljust(512, b"\0")


@contextmanager
def time_service(folder):
    """A service that puts the time on signatures, on this computer. It uses time.pem and time.key in the folder."""
    settings = folder / "time.cnf"
    settings.write_text(f"[tsa]\ndefault_tsa = own\n[own]\nserial = {folder}/serial\ndefault_policy = 1.2.3.4.1\ndigests = sha256\nsigner_digest = sha256\n"
                        f"signer_cert = {folder}/time.pem\nsigner_key = {folder}/time.key\ncerts = {folder}/time.pem\nordering = no\ntsa_name = no\ness_cert_id_chain = no\n")

    class Clock(BaseHTTPRequestHandler):
        def do_POST(self):
            (folder / "question").write_bytes(self.rfile.read(int(self.headers["Content-Length"])))
            subprocess.run(["openssl", "ts", "-reply", "-config", settings, "-queryfile", folder / "question", "-out", folder / "answer"], capture_output=True, check=True)
            self.send_response(200)
            self.send_header("Content-Type", "application/timestamp-reply")
            self.end_headers()
            self.wfile.write((folder / "answer").read_bytes())

        def log_message(self, *_):
            pass

    server = HTTPServer(("127.0.0.1", 0), Clock)
    Thread(target=server.serve_forever, daemon=True).start()
    try:
        yield f"http://127.0.0.1:{server.server_port}"
    finally:
        server.shutdown()
        server.server_close()


class Signatures(unittest.TestCase):
    def setUp(self):
        self.folder = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, self.folder)
        self.file = self.folder / "Engine.Core.dll"
        self.file.write_bytes(small_program())

    def sign(self, **settings):
        environment = {name: value for name, value in os.environ.items() if not name.startswith("SIGN_")} | settings
        return subprocess.run([ROOT / "tools/sign.sh", self.file], capture_output=True, text=True, env=environment, check=False)

    def command(self, body):
        """The program of another certificate."""
        file = self.folder / "command.sh"
        file.write_text(f"#!/bin/sh\n{body}\n")
        file.chmod(0o755)
        return str(file)

    def test_a_signed_file_is_right_until_something_in_it_changes(self):
        self.assertEqual(["Engine.Core.dll is not signed."], check_signatures.find_problems([self.file], False))
        self.assertEqual(0, self.sign().returncode)
        self.assertEqual([], check_signatures.find_problems([self.file], False))
        data = bytearray(self.file.read_bytes())
        data[600] ^= 1
        self.file.write_bytes(data)
        self.assertEqual(["Engine.Core.dll was changed after it was signed."], check_signatures.find_problems([self.file], False))

    def test_the_certificate_for_tests_is_never_for_customers(self):
        self.sign()
        self.assertIn("is signed with the certificate for tests", check_signatures.find_problems([self.file], True)[0])

    def test_the_bought_certificate_and_a_time_service_take_the_place_of_those_for_tests(self):
        for name, purpose in (("code", "codeSigning"), ("time", "critical,timeStamping")):
            subprocess.run(["openssl", "req", "-x509", "-newkey", "rsa:3072", "-nodes", "-days", "9", "-subj", "/CN=Somebody", "-addext", f"extendedKeyUsage={purpose}",
                            "-addext", "keyUsage=digitalSignature", "-keyout", self.folder / f"{name}.key", "-out", self.folder / f"{name}.pem"], capture_output=True, check=True)
        command = self.command(f'"{check_signatures.SIGNER}" sign -certs "{self.folder}/code.pem" -key "{self.folder}/code.key" -h sha256 -in "$1" -out "$1.new" && mv "$1.new" "$1"')
        with time_service(self.folder) as address:
            result = self.sign(SIGN_COMMAND=command, SIGN_TIME_SERVICE=address)
        self.assertEqual((0, ""), (result.returncode, result.stderr))
        self.assertEqual([], check_signatures.find_problems([self.file], True))

    def test_a_signature_without_a_time_is_noticed(self):
        self.sign()
        test, new = ROOT / ".tools/test-certificate", self.folder / "new.dll"
        self.file.write_bytes(small_program())
        subprocess.run([check_signatures.SIGNER, "sign", "-certs", test / "code.pem", "-key", test / "code.key", "-in", self.file, "-out", new], capture_output=True, check=True)
        new.replace(self.file)
        self.assertEqual(["Engine.Core.dll was signed without a trusted time. It would end with the certificate."], check_signatures.find_problems([self.file], False))

    def test_signing_stops_when_nobody_tells_the_time_or_the_certificate_does_not_answer(self):
        self.sign()
        before = self.file.read_bytes()
        result = self.sign(SIGN_COMMAND=self.command("exit 0"), SIGN_TIME_SERVICE="http://127.0.0.1:9")
        self.assertEqual(1, result.returncode)
        self.assertIn("got no time from http://127.0.0.1:9", result.stderr)
        self.assertEqual(before, self.file.read_bytes())
        result = self.sign(SIGN_COMMAND=self.command("exit 3"))
        self.assertEqual(1, result.returncode)
        self.assertIn("did not sign Engine.Core.dll", result.stderr)

    def test_all_our_programs_and_libraries_are_known_and_those_of_others_are_not(self):
        names = check_signatures.our_names()
        for name in ("Engine.Core.dll", "App.Site.exe", "BusinessEngine.exe", "Business Engine.exe", "Modules.Restaurant.dll", "Connectors.Punjab.dll"):
            self.assertIn(name, names)
        for name in ("coreclr.dll", "libSkiaSharp.dll", "System.Text.Json.dll", "e_sqlite3.dll"):
            self.assertNotIn(name, names)

    def test_a_version_for_customers_needs_the_certificate_the_keys_and_the_address(self):
        key = self.folder / "key.pem"
        key.write_text("-----BEGIN PUBLIC KEY-----\n-----END PUBLIC KEY-----\n")
        environment = {"PATH": os.environ["PATH"], "HOME": os.environ["HOME"], "LICENCE_KEYS": str(key), "ONLINE_SERVICE": "http://example.com"}
        for script in ("build_setup.sh", "build_update.sh"):
            with self.subTest(script):
                result = subprocess.run([ROOT / "tools" / script, key], capture_output=True, text=True, env=environment, check=False)
                self.assertEqual(2, result.returncode)
                self.assertIn("SIGN_COMMAND ONLINE_SERVICE", result.stderr)
                self.assertNotIn("LICENCE_KEYS", result.stderr)


if __name__ == "__main__":
    unittest.main()
