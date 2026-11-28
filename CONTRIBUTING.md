# Contributing

Bug reports, interface translations and pull requests are welcome.

Translato is licensed under GPL-3.0-or-later. By opening a pull request, you agree that your contribution is released under the same license.

## Reporting bugs

[Open an issue](https://github.com/KrintCoding/Translato/issues/new/choose) and pick **Bug report**. The form asks for:

- your Windows version;
- the Translato version (**Settings → About**);
- the translation service and recognition engine you use;
- steps to reproduce the problem.

The error log often helps. It is at `%AppData%\Translato\error.log`, and API keys are masked in it. A screenshot of the area you translated is also useful if it contains nothing private.

Security problems go through [SECURITY.md](SECURITY.md), not public issues.

## Pull requests

1. Set up the build as described in [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md).
2. Keep each pull request to one change.
3. Run the self-tests:

   ```powershell
   dotnet run --project tools/Translato.Smoke -- --selftest
   ```

4. If you changed recognition or layout, run the smoke suite and look through the images it saves:

   ```powershell
   dotnet run --project tools/Translato.Smoke -- --suite artifacts/suite --fake
   ```

The **Build** workflow runs the same self-tests and smoke suite on every pull request.

Code comments are mostly in Russian. English comments are fine in new code.

## Interface translations

Strings are in `src/Translato/Strings/<lang>.json`. A key missing from a language falls back to `en.json`.

To add a language:

1. Copy `en.json` to `<lang>.json`.
2. Translate the values. Keep placeholders such as `{0}` as they are.
3. Add the language to `Loc.Available` in `src/Translato/Core/Loc.cs`.

Use the terms Windows itself uses in your language, for example for *Settings* and *Credential Manager*.
