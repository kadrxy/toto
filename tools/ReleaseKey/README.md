# ReleaseKey (owner only)

Makes and keeps TOTO's release signing key: the ECDSA P-256 key whose public half the app embeds
(`UpdateSignature.PublicKeyBase64`) and whose private half `tools/package.ps1` signs every release zip with.

The key lives in two places:

- the key file `package.ps1` reads: `%LOCALAPPDATA%\TrialsOverlay-release\signing-key.bin` (DPAPI, this Windows user only);
- one line in an env file you name, `TOTO_RELEASE_SIGNING_KEY=<base64>`: the key as a password-encrypted PKCS#8
  (PBES2, AES-256-CBC, PBKDF2-HMAC-SHA256, 600000 iterations). It opens anywhere with the password; OpenSSL opens it too
  when the password is ASCII (OpenSSL on Windows reads other characters in the console's code page, not as UTF-8).

Run it from PowerShell or Windows Terminal, in the repository root. The password is typed hidden there; it is never an
argument or an environment variable. Git Bash's own window (mintty) and other pipes cannot hide it, so the tool refuses
there. Prefer an ASCII password (letters, digits, punctuation).

```powershell
# A new key: appends the TOTO_RELEASE_SIGNING_KEY line (and a comment line) to the env file, then writes the key file,
# and prints the public key. Refuses, changing nothing, if the key file exists or the env file already has the line.
dotnet run --project tools/ReleaseKey -- new --env <env file>

# Confirms the env file's line opens with the password and holds the key file's key. Changes nothing.
dotnet run --project tools/ReleaseKey -- check --env <env file>

# Writes the key file from the env file's line (a new PC, a lost key file). Refuses if the key file exists.
dotnet run --project tools/ReleaseKey -- restore --env <env file>
```

`new` only appends: every byte already in the env file stays as it is, and no other line of it is ever shown.

- Close the env file in every editor before `new`: an editor that saves its older copy afterwards drops the new line.
  Run `check` once the file is saved and closed, before you rely on the line or copy it.
- Keep the password somewhere other than the env file.
- Keep a second copy of the `TOTO_RELEASE_SIGNING_KEY` line off this PC (a USB stick, your cloud storage).
- After `new`, the app's `UpdateSignature.PublicKeyBase64` (and its pinning test) takes the printed public key; releases
  built before that change cannot verify a zip signed with the new key.
- `--password-stdin` is for the tool's tests only: it reads the passwords as UTF-8 lines from a redirected stdin.
