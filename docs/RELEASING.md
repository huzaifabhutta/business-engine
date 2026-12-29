# Publishing a version

For us, not for customers.

## Once: the key for updates

Every installed program holds a public key, and only installs updates that were signed with the private key that belongs to it.

```sh
dotnet run --project src/App.Release -- --new-key ~/keys/update-private.pem ~/keys/update-public.pem
```

- Whoever has the private key can install programs at every customer. It never goes into the repository, to a server, or into a chat.
- If it is lost, no installed program accepts an update any more, and somebody has to visit every shop. Keep two copies in different places.
- This key is not the certificate that Windows asks about when somebody opens a downloaded program. That one has to be bought.

## Every time

1. Raise `<Version>` in `Directory.Build.props`. A site never goes back to an older version, so each published version needs a new number.
2. Run `./check.sh --full`.
3. Run `tools/build_update.sh ~/keys/update-private.pem`. It makes two packages in `artifacts/updates`, one for ordinary computers and one for ARM. Beside each is a small text with its signature.
