# Security policy

## Reporting a vulnerability

Don't open a public issue for a security problem. Report it privately on the repository's **Security** tab with **Report a vulnerability**.

Include:

- what an attacker could do;
- steps to reproduce;
- the Translato version (**Settings → About**).

You should get a reply within a week.

## Supported versions

Only the latest release gets security fixes.

## Scope

These areas matter most:

- **API key storage.** Keys are stored in Windows Credential Manager. They must never be written to settings, logs or error messages.
- **Network requests.** Each key is sent only to its own service. Translation requests don't follow redirects. Plain HTTP is allowed only for a server on the same PC, or for a server on the local network when no key is sent.
- **Updates.** The installer is downloaded only from `https://github.com/` release assets into `%LocalAppData%\Translato.Update`. Its SHA-256 checksum must match the digest GitHub publishes for the asset before it runs. An update without a digest is skipped.
- **Untrusted input.** On-screen text and responses from translation services must not be able to control the app.
