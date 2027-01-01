# Publishing a version

For us, not for customers.

## Once: the key for updates

Every installed program holds a public key, and only installs updates that were signed with the private key that belongs to it.

```sh
dotnet run --project src/Apps/App.Release -- --new-key ~/keys/update-private.pem ~/keys/update-public.pem
```

- Whoever has the private key can install programs at every customer. It never goes into the repository, to a server, or into a chat.
- If it is lost, no installed program accepts an update any more, and somebody has to visit every shop. Keep two copies in different places.
- This key is not the certificate that Windows asks about when somebody opens a downloaded program. That one has to be bought, see below.

## Once: the key for licences

```sh
dotnet run --project src/Apps/App.Cloud -- --new-licence-key
```

- The first line goes into `ENGINE_LICENCE_KEY` of the online service, and nowhere else. Whoever has it can make licences for everybody.
- The second one goes into a text file, `licence-keys.txt`, which is built into the programs. It may hold several keys, one in a line. So a new key can be added in one version, and the old one taken out a few versions later.
- If the private key is lost, no licence can be renewed, and all sites stop taking new orders after 35 days at the latest. Keep two copies in different places. With a new key, every site needs a version that knows it before then.

## The program of our team

`App.Admin` adds businesses, gives licence keys, records payments and offers updates. It reads the same settings as the online service, and needs two more:

```sh
export ENGINE_DATABASE_OWNER=...                               # the user that owns the tables. App.Cloud --prepare has to run with it first
export ENGINE_ONLINE_ADDRESS=https://online.example.com        # for the links to owners
App.Admin --invite huma "Huma"                                 # prints a link for the first admin. It works once, for 7 days
App.Admin --address http://127.0.0.1:5095
```

- Its pages are inside the program and nowhere else. The first one says which businesses need us and why.
- Support sees no payments and no buttons for licences, and the service refuses them too.
- It speaks only http, so a server for https belongs in front of it, with an address of its own.
- Best let only the network of our office reach that address. The password and the authenticator app are the second wall, not the first.
- If no admin can sign in any more, `--invite` with the same name makes a new link.
- Each branch that went live leaves the recovery key of its backups with the online service. An admin can show it, and the list on the page **Team** then says so. In the database it is encrypted with `ENGINE_SECRET_KEY`, so keep a copy of that one in a second place.

## Licences of customers

The program above does the same with buttons. These commands are for whoever is at the server:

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
3. Name what a version for customers needs. Both scripts below stop at once if one is missing:

   ```sh
   export SIGN_COMMAND=~/keys/sign-with-certificate.sh        # the certificate for Windows, see below
   export LICENCE_KEYS=~/keys/licence-keys.txt                # the public keys for licences
   export ONLINE_SERVICE=https://online.example.com           # where records are sent to
   ```

4. Run `tools/build_update.sh ~/keys/update-private.pem`. For each edition, it makes two packages in `artifacts/updates`, one for ordinary computers and one for ARM. Beside each is a small text with its signature.
5. Run `tools/build_setup.sh ~/keys/update-public.pem`. For each edition, it makes `Setup.exe` for both kinds of computer in `artifacts/setup`, for new customers, and checks what is inside. It refuses while a package of the React pages has a known serious weakness, so it needs the internet. Never give a customer one that was built with `test`: it would refuse every update and ask for no licence.

Each kind of business has a program of its own, an edition (`docs/ENGINE.md`, 3.1). Both scripts make all of them. `EDITION=Restaurant` in front of a script makes only that one. All have the same version number.

## Another edition

Its folder in `src/Businesses` needs `Edition.props` and `Program.ico`. Before the first customer gets it, look at the names once more: `Product` and `Program` name the folders, the service and the updates of every installed program, and can never change afterwards. The ports must not meet those of another edition. `tools/test_editions.py` checks that.

## The certificate for Windows

It tells Windows who made a program. Without one that Windows trusts, it warns people who open a downloaded `Setup.exe`: "Windows protected your PC". They have to press **More info** and **Run anyway**. It is not the key for updates above, and does not replace it.

**What is signed:** `Setup.exe`, its uninstaller, and every program and library of ours in it. Those of others, such as Microsoft, keep the signature that they have. Each signature gets the time from a trusted service, so a program stays valid after the certificate has ended. If that service does not answer, the build stops: check the internet and build again. `tools/check_setup.py` refuses a file that is not signed, was changed afterwards, has no such time, or has the certificate for tests in a version for customers.

**Until one is bought**, `tools/build_setup.sh test` signs with a certificate that it makes itself. Windows does not trust it, so nothing changes for whoever opens the file.

**Buying it**

1. The company has to be registered, with an address and a phone number that others can look up. The certificate names it, and Windows shows that name.
2. Compare prices again. In December 2026 they were about 250 to 600 US dollars a year. Ask the seller first whether they accept companies from Pakistan, and which papers they want.
3. Choose one for **code signing** whose key stays in the cloud of the seller or on a USB stick. Since 2023, no seller may give the key as a file.
4. Even then, Windows can still warn for the first downloads, until enough people have installed the program.

**Using it**

1. Install the program of the seller on the computer where versions are built, and sign in.
2. Write a small script that signs the one file whose path it gets, with SHA-256, for example with `osslsigncode sign -pkcs11module …`. It does not have to add the time.
3. Name that script in `SIGN_COMMAND`. Nothing else changes.

**Renewing it:** a certificate is valid for at most 460 days. Buy the next one a month before the end. Programs that were signed before stay valid. Sign in with the new one and build the next version.

**If the key is lost or stolen**

1. Tell the seller at once, by phone. They withdraw the certificate from the moment that you name, and programs that were signed before then stay valid.
2. Buy a new one, raise the version, build again, and offer that version to everyone.
3. Remove every `Setup.exe` that was signed after that moment from wherever it can be downloaded.
4. Updates are not in danger, because sites only accept those with our own key for updates.

## What Setup.exe does

These are the names of the restaurant edition. Others have their own, so two editions can be on one computer.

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

- `1.2.0` alone is the restaurant edition. Others are named in front, such as `--offer OtherEngine-1.2.0 everyone`. `--release` prints the right words. Each site only ever gets its own edition.
- A site asks every few hours. It downloads in the background, and goes on after a broken connection.
- It installs when no order is open and nobody did anything for 30 minutes: between 3 and 7 in the morning, or just after the computer was switched on. A backup is always made first.
- If the new version does not start there, the site goes back to the old one with all its records, and does not try that version again. Publish the repaired program under a new number.
- Taking a version back does not change sites that use it already. They need a newer one.
- The launcher itself is only updated with a new `Setup.exe`.
