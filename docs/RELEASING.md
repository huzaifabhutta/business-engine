# Publishing a version

For us, not for customers.

## Once: the key for updates

Every installed program holds a public key, and only installs updates that were signed with the private key that belongs to it.

```sh
dotnet run --project src/Apps/App.Release -- --new-key ~/keys/update-private.pem ~/keys/update-public.pem
```

- Whoever has the private key can install programs at every customer. It never goes into the repository, to a server, or into a chat.
- If it is lost, no installed program accepts an update any more, and somebody has to visit every shop. Keep two copies in different places.
- This key is not the certificate that Windows asks about when somebody opens a downloaded program. That one has to be bought.

## Once: the key for licences

```sh
dotnet run --project src/Apps/App.Cloud -- --new-licence-key
```

- The first line goes into `ENGINE_LICENCE_KEY` of the online service, and nowhere else. Whoever has it can make licences for everybody.
- The second one goes into a text file, `licence-keys.txt`, which is built into the programs. It may hold several keys, one in a line. So a new key can be added in one version, and the old one taken out a few versions later.
- If the private key is lost, no licence can be renewed, and all sites stop taking new orders after 35 days at the latest. Keep two copies in different places. With a new key, every site needs a version that knows it before then.

## Licences of customers

```sh
App.Cloud --sites                                              # until when each one is paid and valid
App.Cloud --paid BUSINESS-ID SITE-ID 2027-06-30                # the last day that was paid
App.Cloud --stop-licence BUSINESS-ID SITE-ID                   # no more renewals. The present licence still works until its end
App.Cloud --continue-licence BUSINESS-ID SITE-ID
App.Cloud --replace BUSINESS-ID SITE-ID                        # for a new computer. The old one gets no more renewals
```

Each site hears of it within a day.

## Every time

1. Raise `<Version>` in `Directory.Build.props`. A site never goes back to an older version, so each published version needs a new number.
2. Run `./check.sh --full`.
3. Run `tools/build_update.sh ~/keys/update-private.pem`. It makes two packages in `artifacts/updates`, one for ordinary computers and one for ARM. Beside each is a small text with its signature.

4. Run `tools/build_setup.sh ~/keys/update-public.pem`. It makes `Setup.exe` for both kinds in `artifacts/setup`, for new customers, and checks what is inside. It refuses while a package of the React pages has a known serious weakness, so it needs the internet. Never give a customer one that was built with `test`: it would refuse every update.

## The signature for Windows

Without a certificate that Windows trusts, it warns people who open a downloaded `Setup.exe`: "Windows protected your PC". They have to press **More info** and **Run anyway**. Until a certificate is bought, `tools/sign.sh` signs with one for tests, which changes nothing for them. Afterwards, `SIGN_COMMAND` names the program of the certificate, which gets the path of each file.

## What Setup.exe does

- It puts the program into `Program Files\Business Engine`: a small launcher, and each version in a folder of its own.
- It makes the service **Business Engine**, which starts with the computer and after a crash. The service has few rights. People at the computer may start and stop it.
- It lets the ports 5080 and 5443 through the firewall, 5081 and 5444 for the test database of a live restaurant, and 5090 and 5453 for the invented restaurant, only in networks that Windows calls private. Nothing listens there before a manager shares the program. Everything goes over 5443, which is encrypted. 5080 only offers the certificate that a new device needs.
- The records are in `ProgramData\BusinessEngine`. Only the service and managers of the computer can open the folder.
- Over an older version, it first tries the new one with a copy of the records in reserve, and goes back if that does not start.
- Removing the program never deletes records or backups.
- `Setup.exe /S` installs without questions.

Other computers in the shop need no installation. They open the address of the main computer in a browser, which leads them through trusting it once.

## Offering it

The cloud keeps the versions in the folder that `ENGINE_RELEASES` names. It cannot sign, so whoever breaks into it still cannot install anything at a customer.

```sh
App.Cloud --release BusinessEngine-1.2.0-x64.zip      # and the same for arm64; the .json file has to be beside it
App.Cloud --offer 1.2.0 SITE-ID                       # a few sites that you can call
App.Cloud --sites                                     # the next day: do they have the version, and no new errors?
App.Cloud --offer 1.2.0 everyone
App.Cloud --withdraw 1.2.0                            # if something is wrong
```

- A site asks every few hours. It downloads in the background, and goes on after a broken connection.
- It installs when no order is open and nobody did anything for 30 minutes: between 3 and 7 in the morning, or just after the computer was switched on. A backup is always made first.
- If the new version does not start there, the site goes back to the old one with all its records, and does not try that version again. Publish the repaired program under a new number.
- Taking a version back does not change sites that use it already. They need a newer one.
- The launcher itself is only updated with a new `Setup.exe`.
