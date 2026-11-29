---
sidebar_position: 23
---

# elm-server を OS のサービスとして動かす

このガイドは、`elm-server` を常時動かす顧客の管理者向けだ。OS のサービスとして動かし、マシンの起動と一緒に起動し、失敗したときは起動し直すようにする。対象は、systemd の Linux、launchd の macOS、Windows だ。

次のことは、すでに知っているものとする。

- [ライセンスサーバーを動かして .NET のアプリでフローティングライセンスのリースを受ける](../tutorials/use-a-floating-license.md)のように、サーバーを準備する方法。
- [elm-service でサーバーライセンスをアクティベーションする](activate-a-server-license-with-elm-service.md)のように、サーバーがライセンスを受け取る方法。

<!-- steps:e2e tests=SystemdServiceTests.Systemd_ThePageSteps_RunRestartAndStopTheServer,SystemdServiceTests.Systemd_HardenedUnit_LendsAndTakesBackALease,LaunchdServiceTests.Launchd_ThePageSteps_RunRestartAndStopTheServer,WindowsServiceTests.NewService_ThePageSteps_StartActivateAndStopTheServer -->

## 始める前に

次のものが要る。

- そのマシン用の `elm-server` と `elm`。
  - [Releases のページ](https://github.com/YUKIKEDA/ElasticLM/releases)のアーカイブ `elm-server-<version>-<RID>` と `elm-<version>-<RID>` から取り出す。
  - `SECURITY.md` の [Checking a download](https://github.com/YUKIKEDA/ElasticLM/blob/main/SECURITY.md#checking-a-download) のとおりに確かめておく。
- ベンダーのルート公開鍵（下では `root.pub.pem`）と、製品 ID（下では `acme-cad`）。
- ベンダーの `elm-service` で作ったサーバーライセンスのライセンスキーと、そのサービスのアドレス（下では `https://licensing.example.com`）。設定 `service.url` があれば、サーバーはそのあと、そこで自分でライセンスを更新する（[オンラインで更新する](activate-a-server-license-with-elm-service.md#オンラインで更新する)）。
- 管理者のターミナル。
  - Linux と macOS では `sudo`。
  - Windows では「管理者として実行」で開いた PowerShell 7。

### ベンダーがサーバーライセンスのファイルを手作業で発行するとき

ベンダーがサーバーライセンスのファイルを手作業で発行するなら、次のようにする。

1. `service.url` とアクティベーションの手順を省く。
2. 最初の起動が書く行（Windows ではイベントログにある）から、インストール鍵のサムプリントとマシンフィンガープリントをベンダーに送る。
3. 送られてきたファイルを `license` のパスに、サービスのアカウントを持ち主にして置く。Linux なら、たとえば次のように置く。

   ```shell
   sudo install -m 0600 -o elm-server -g elm-server server.elmlic /var/lib/elm-server/
   ```

### ファイルを置く場所

下の各節は、ファイルを次の場所に置く。表のあとの規則を守るなら、別の場所でもよい。

| 置くもの | Linux | macOS | Windows |
| --- | --- | --- | --- |
| `elm-server`、`elm`、設定ファイル、`root.pub.pem` | `/opt/elm-server/`（プログラム）、`/etc/elm-server/`（設定とルート鍵） | `/usr/local/elm-server/` | `C:\Program Files\elm-server\` |
| データフォルダーと、サーバーライセンスのファイル | `/var/lib/elm-server` | `/Library/Application Support/elm-server` | `C:\ProgramData\elm-server` |
| サービスの定義 | `/etc/systemd/system/elm-server.service` | `/Library/LaunchDaemons/elm-server.plist` | サービスコントロールマネージャーに登録する |
| 運用ログ | ジャーナル | `/Library/Logs/elm-server/elm-server.log` | Application のイベントログ |
| アカウント | システムユーザー `elm-server` | ロールアカウント `_elm-server` | LocalSystem |

規則は次のとおりだ。

- **プログラム、設定ファイル、ルート鍵、サービスの定義と、その上のすべてのフォルダーは、root（Windows では管理者）だけが書き込めるようにする。**
  - `elm-server` や `elm` を置き換えられる者は、サービスのアカウントの権限で自分のコードを動かせる。このアカウントは、サーバーのインストール鍵を読み、リースに署名できる。
  - 設定やルート鍵を変えられる者は、サーバーが信頼する鍵と、待ち受ける場所を変えられる。
  - サービスの定義を変えられる者は、root（Windows では LocalSystem）の権限でコードを動かせる。
- **データフォルダーを開けるのは、サービスのアカウントのほかは、Linux と macOS では root、Windows では Administrators グループと SYSTEM だけにする。**
  - このフォルダーには、サーバーのインストール鍵と管理者トークンが入っている。
  - ほかの者が変えられるデータフォルダーを、サーバーは受け付けない（[サーバーが受け付けるフォルダー](../reference/server-configuration.md#サーバーが受け付けるフォルダー)）。
  - サーバーライセンスのファイルも、ここに置く。
- **パスは、設定でもサービスの定義でも、すべて絶対パスで書く。** サーバーは相対パスを、自分が動いているフォルダーから読む。そのフォルダーは、サービスマネージャーが決める。
- **サービスの定義に秘密を書かない。**
  - そこには `ELM_` で始まる変数を設定しない。
  - ライセンスキーは、`elm server activate` に聞かれたときに入力する。
  - 自分の TLS 証明書を使うなら（[自分の TLS 証明書を使う](use-your-own-tls-certificate.md)）、次のようにする。
    - PEM の証明書と鍵のファイル（`tls.certificate` と `tls.key`）で渡す。パスワード付きの PKCS#12 ファイルには `ELM_TLS_PASSWORD` が要るので、ここでは PEM のファイルを使う。
    - 鍵のファイルは、サービスのアカウントだけが読めるようにする。
- **クライアントがポートに届くようにする。** サーバーは、すべての IPv4 アドレスのポート 7070 で待ち受ける。マシンでファイアウォールが動いているなら、そのポートへの TCP の接続を受け入れるようにする。

### 手順の順序

`elm-service` でアクティベーションするサーバーなら、下の各節は、同じ手順を次の順序で進める。

```mermaid
flowchart TD
    U["Linux、macOS: サービスのアカウントを作る"] --> I["プログラム、設定、root.pub.pem を置く"]
    I --> DF["Linux、macOS: データフォルダーを作る"]
    DF --> F["elm-server を一度起動する。Linux、macOS: サービスのアカウントで。Windows: New-Service のあと Start-Service"]
    F --> K["インストール鍵を作り、ライセンスがまだないので止まる"]
    K --> A["elm server activate。Linux、macOS: サービスのアカウントで"]
    A --> M["サービスの定義を入れて起動する。Windows: sc.exe failure のあと Start-Service"]
    M --> R["失敗すると、サービスマネージャーがサーバーをもう一度起動する"]
```

## Linux（systemd）

### Linux でサーバーを準備する

1. サーバー用のシステムユーザーを作る。同じ名前のグループを付け、ログインに使うシェルは付けない。

   ```shell
   sudo useradd --system --user-group --shell /usr/sbin/nologin elm-server
   ```

2. `elm-server`、`elm`、`root.pub.pem` のあるフォルダーで、`elm-server.json` を作る。

<!-- sample: samples/ElmServerService/linux/elm-server.json -->
```json
{
  "product": "acme-cad",
  "listen": "https://0.0.0.0:7070",
  "license": "/var/lib/elm-server/server.elmlic",
  "dataDirectory": "/var/lib/elm-server",
  "service": { "url": "https://licensing.example.com" },
  "trust": { "rootKeys": ["/etc/elm-server/root.pub.pem"] }
}
```

3. プログラム、設定、ルート鍵を、root だけが書き込める場所に置く。データフォルダーは、サーバーのユーザーを持ち主にして、そのユーザーだけが開けるように作る。

   ```shell
   sudo install -d -m 0755 /opt/elm-server /etc/elm-server
   sudo install -m 0755 elm-server elm /opt/elm-server/
   sudo install -m 0644 elm-server.json root.pub.pem /etc/elm-server/
   sudo install -d -o elm-server -g elm-server -m 0700 /var/lib/elm-server
   ```

4. `/` のように、サーバーのユーザーが読めるフォルダーで、そのユーザーとして、ターミナルからサーバーを一度起動する。

   ここから先、`elm-server` と `elm` は root ではなく、サーバーのユーザーで実行する。

   - データフォルダーはそのユーザーのものなので、ほかのユーザー（root も含む）が `elm` のライセンスのコマンドを実行すると、`elm` はそのフォルダーを受け付けない（[elm server](../reference/elm-cli.md#elm-server)）。
   - 自分のフォルダーはそのユーザーが開けないことがあるので、これらのコマンドは、`/` のように、そのユーザーが読めるフォルダーで実行する。

   ```shell
   cd /
   sudo -u elm-server /opt/elm-server/elm-server --config /etc/elm-server/elm-server.json
   ```

   サーバーはデータフォルダーにインストール鍵を作り、まだライセンスがないので、終了コード 1 で止まる。出力される行にはその鍵も載っていて、次のように始まる。

   ```text
   error: The server license '/var/lib/elm-server/server.elmlic' does not exist.
   ```

5. サーバーをアクティベーションする。`sudo` は今のシェルの環境変数を引き継がないので、`elm` がライセンスキーを聞いてくる。そこに貼り付ける。

   ```shell
   sudo -u elm-server /opt/elm-server/elm server activate --product acme-cad --data /var/lib/elm-server --trust /etc/elm-server/root.pub.pem --service https://licensing.example.com --license /var/lib/elm-server/server.elmlic
   ```

   `elm` は終了コード 0 で終わる。ライセンス ID、シーケンス番号 1、書き込んだパスを表示し、続けて次のように表示する。

   ```text
   The server is not running; it reads the license when it starts.
   ```

6. ダウンロードしたファイルのあるフォルダーに戻り（`cd -` で、移る前のフォルダーに戻る）、そこでユニット `elm-server.service` を作る。

<!-- sample: samples/ElmServerService/elm-server.service -->
```ini
[Unit]
Description=ElasticLM floating license server (elm-server)

[Service]
Type=exec
User=elm-server
Group=elm-server
ExecStart=/opt/elm-server/elm-server --config /etc/elm-server/elm-server.json
Restart=on-failure
RestartSec=5
TimeoutStopSec=60
NoNewPrivileges=yes
ProtectSystem=strict
ReadWritePaths=/var/lib/elm-server
ProtectHome=yes
PrivateTmp=yes
PrivateDevices=yes
CapabilityBoundingSet=
RestrictAddressFamilies=AF_UNIX AF_INET AF_INET6
ProtectKernelTunables=yes
ProtectKernelModules=yes
ProtectKernelLogs=yes
ProtectControlGroups=yes
ProtectClock=yes
ProtectHostname=yes
RestrictNamespaces=yes
RestrictRealtime=yes
RestrictSUIDSGID=yes
LockPersonality=yes
MemoryDenyWriteExecute=yes
SystemCallArchitectures=native
SystemCallFilter=@system-service
SystemCallErrorNumber=EPERM

[Install]
WantedBy=multi-user.target
```

### ユニットを置く

7. ユニットを置き、サーバーを起動する。

   ```shell
   sudo install -m 0644 elm-server.service /etc/systemd/system/
   sudo systemctl daemon-reload
   sudo systemctl enable --now elm-server
   ```

   `enable` で、これからはマシンの起動と一緒にサーバーが起動する。`--now` で、今すぐ起動する。

サーバーの運用ログはジャーナルに書かれる。

- `sudo journalctl -u elm-server` で見られる。待ち受けを始めると `server.started: listening on port 7070 …` の行が出る。
- ジャーナルを読めるのは、root と、ディストリビューションがジャーナルを読むことを許すグループ（多くは `systemd-journal` か `adm`）のメンバーだけだ。

サーバーそのものに問い合わせるには、`sudo -u elm-server /opt/elm-server/elm server status --data /var/lib/elm-server` を実行する。次のものが表示される。

- サーバーライセンス。
- 起動のあとのリースの再登録の期間中かどうか（動いているアプリが、持っているリースを知らせてくるのを待っているか。[フローティングライセンス](../explanation/floating-licenses.md)）。
- 使用中のシート。

### ユニットの各行の役割

- `Type=exec`: `elm-server` が動き出した時点で、systemd はサービスが起動したとみなす。
- `Restart=on-failure` と `RestartSec=5`: サーバーが 0 以外の終了コードで終わるか、`SIGKILL` などのシグナルで止められると、systemd は 5 秒後にもう一度起動する。`systemctl stop` による停止（`SIGTERM` を送る）は失敗に当たらない。
- `TimeoutStopSec=60`: systemd は、サーバーが止まるのを 60 秒待ち、そのあとで強制終了する（[サーバーを止めて記録を確かめる](#サーバーを止めて記録を確かめる)）。この設定がないと、systemd は既定の時間だけ待つ。その時間はマシンの systemd の設定で決まる（Ubuntu 26.04 では 90 秒）。

### 守りを固める行が制限すること

`TimeoutStopSec` より後の行は、サーバーの欠陥を突くなどして、サーバーのプロセスの中でコードを動かした人ができることを狭める（各行の説明は [systemd.exec(5)](https://www.freedesktop.org/software/systemd/man/latest/systemd.exec.html) にある）。効くのは、systemd がこのユニットから起動したプロセスだけだ。`sudo -u elm-server` で起動したものなど、同じユーザーのほかのプロセスには効かない。

- `NoNewPrivileges=yes`、空の `CapabilityBoundingSet=`、`RestrictSUIDSGID=yes`: プロセスは Linux のケーパビリティを 1 つも持たず、set-user-ID のプログラムを実行しても特権を得られず、set-user-ID や set-group-ID のファイルも作れない。
- `ProtectSystem=strict` と `ReadWritePaths=/var/lib/elm-server`: ファイルシステムは、プロセスからは読み取り専用になる。書き込めるままなのは、次のものだ。
  - データフォルダー。`ReadWritePaths=` が指定している。データフォルダー、ライセンス、利用ログをほかの場所に移さないかぎり（下で説明する）、サーバーが書くものはすべてここにある。
  - 自分専用の `/tmp` と `/var/tmp`。`PrivateTmp=` が用意する（次の項目）。
  - `/dev`、`/proc`、`/sys`。systemd.exec(5) は、これらを `ProtectSystem=strict` の対象から外している。
- `ProtectHome=yes`、`PrivateTmp=yes`、`PrivateDevices=yes`:
  - ホームフォルダーは見えない。
  - `/tmp` と `/var/tmp` は自分専用のものになる。ほかのプロセスとは共有せず、実行が終わると残らない。
  - ハードウェアのデバイスも見えない。
- `RestrictAddressFamilies=AF_UNIX AF_INET AF_INET6`: 開けるソケットの種類は、サーバーが使うもの、つまりデータフォルダーにあるローカルの管理用のソケットと、接続と名前解決に使う IPv4 と IPv6 だけになる。
- `SystemCallArchitectures=native`: プロセスが使えるのは、そのマシンのアーキテクチャのシステムコールだけになる。
- `SystemCallFilter=@system-service` と `SystemCallErrorNumber=EPERM`: systemd がサービス向けにまとめたシステムコールの一覧（`systemd-analyze syscall-filter @system-service` で表示できる）にないシステムコールは、エラー `EPERM` で失敗する。

次の行は、それぞれ、さらに 1 つのことをできなくする。

| 設定 | プロセスができなくなること |
| --- | --- |
| `ProtectKernelTunables` | カーネルの設定を変える |
| `ProtectKernelModules` | カーネルモジュールを読み込む |
| `ProtectKernelLogs` | カーネルのログを読む |
| `ProtectControlGroups` | コントロールグループを変える |
| `ProtectClock` | 時計を設定する |
| `ProtectHostname` | ホスト名を設定する |
| `RestrictNamespaces` | 名前空間を作る |
| `RestrictRealtime` | リアルタイムのスケジューリングを使う |
| `LockPersonality` | 実行ドメインを変える |
| `MemoryDenyWriteExecute` | 書き込みと実行の両方ができるメモリを作る |

これらの行でも、次のことは止められない。

- プロセスはデータフォルダーを読み書きできる。そのため、その中のコードは、上の規則のとおり、インストール鍵と管理者トークンを読み、リースに署名し、記録を変えられ、ローカルの管理用のソケットも使える。
- `/etc` の中のファイルなど、どのユーザーでも読めるファイルは読める。
- ネットワークのどのアドレスにも接続できる。

macOS と Windows のサービスには、このような制限はない。

### これらの行を知っている systemd の版

このユニットは、Ubuntu 26.04 の systemd 259 で試した。これらの行でいちばん新しい `ProtectClock=` は、systemd 245 で入った（行ごとの版は systemd.exec(5) にある）。

systemd は、知らない行を無視する。

- ユニットのファイルと行を示す警告をジャーナルに書く。systemd 259 は次の行を書く。版によって書き方は違う。

  ```text
  /etc/systemd/system/elm-server.service:<line>: Unknown key '<name>' in section [Service], ignoring.
  ```

- その制限なしでサーバーを動かす。

古い systemd では、`daemon-reload` のあとに `sudo journalctl -b | grep 'elm-server.service'` でこのような警告を探す。

ユニットを置いたあと、`sudo systemd-analyze security elm-server` を実行すると、設定ごとの一覧が表示される。最後の行に、ユニットの露出の度合いが出る。

```text
Overall exposure level for elm-server.service: 1.7 OK
```

これらの行のないユニットでは 9.2（UNSAFE）だった。

### ユニットでは起動しないとき

上のようにターミナルからは起動するのに、ユニットでは起動しないときは、`sudo journalctl -u elm-server` で理由を探す。次の設定をするときは、ユニットで許すものを変える。

- **別のデータフォルダー。** `dataDirectory` を別のフォルダーにするなら、上のとおりにそのフォルダーを作り、`ReadWritePaths=` の `/var/lib/elm-server` をそのフォルダーに置き換える。
- **サーバーが書く、データフォルダーの外のファイル。** サーバーライセンス（`license`）や利用ログ（`log.usage`。[elm-server の設定](../reference/server-configuration.md)）をデータフォルダーの外に置くなら、次のようにする。
  - それぞれのフォルダーを、データフォルダーと同じように `elm-server` を持ち主にして作り、`ReadWritePaths=` に空白で区切って足す。
  - `ReadWritePaths=` はそのフォルダーの書き込みの保護を外すだけで、持ち主とモードが許さない場所に書けるようにはしない。
  - `ReadWritePaths=` に書いたフォルダーがないと、サーバーが動く前にユニットが止まり、`error:` の行は出ない。
  - フォルダーを `ReadWritePaths=` に足さないと、サーバーは起動の途中で止まる。
    - 利用ログなら、次の行が出る。

      ```text
      error: The usage log '…' cannot be written: Read-only file system …
      ```

    - `service.url` があるときのライセンスなら、次の行が出る。

      ```text
      error: service.url is set, and the server license path '…' cannot be written: …
      ```

  - `service.url` がなければ、サーバーはライセンスを読むだけなので、そのフォルダーは足さなくてよい。
- **サーバーが読むファイル。** プロセスからは `/home`、`/root`、`/run/user` の下のファイルが見えず、`/tmp` も自分専用のものになる。そのため、設定ファイル、サーバーライセンス、ルート鍵と、使うなら TLS の証明書と鍵のファイルは、`/etc/elm-server` やデータフォルダーのような別のフォルダーに置く。
- **1024 より小さいポート。** カーネルの既定（`net.ipv4.ip_unprivileged_port_start` が 1024）では、root でないユーザーは、そのようなポートで待ち受けられない。
  1. その権利をプロセスに渡す `AmbientCapabilities=CAP_NET_BIND_SERVICE` を足す。
  2. `CapabilityBoundingSet=` の行を、その権利を残す `CapabilityBoundingSet=CAP_NET_BIND_SERVICE` に変える。空の行のままだと、systemd はその権利を落とす。サーバーは権利がないときと同じく、起動の途中で次の行を出して止まる。

     ```text
     error: elm-server cannot listen on … Permission denied
     ```

  3. `listen` にポートを設定し、ファイアウォールでそのポートを通す。

ユニットを変えたら、手順 7 のとおりに置き直し、`sudo systemctl daemon-reload` と `sudo systemctl restart elm-server` を実行する。

## macOS（launchd）

### macOS でサーバーを準備する

1. アーカイブを Web ブラウザーでダウンロードしたなら、確かめたあと、取り出す前に、隔離の属性を外す。

   ```shell
   xattr -d com.apple.quarantine <archive>
   ```

   - 属性のないアーカイブでは、`xattr` がそのことを表示する。そのときは外すものはない。
   - 外さないと、macOS の Gatekeeper がプログラムを開かない（[セキュリティモデル](../explanation/security-model.md#リリースとこのサイト)）。

2. サーバー用に、どちらも `_elm-server` という名前のグループとロールアカウントを作る。
   - `sysadminctl` がロールアカウントを作るのは、450 から 499 までのユーザー ID を指定したときだけだ。
   - `-GID` を付けないと、アカウントのグループは `staff` になる。このグループには Mac のすべてのユーザーが入っている。
   - その範囲で、アカウントとグループが使っている ID を一覧し、どちらでも空いている ID を選ぶ。
   - 下のコマンドは 451 を使っているので、選んだ ID に置き換える。`id` の出力にも、その ID が表示される。

   ```shell
   dscl . -list /Users UniqueID | awk '$2 >= 450 && $2 < 500'
   dscl . -list /Groups PrimaryGroupID | awk '$2 >= 450 && $2 < 500'
   sudo dseditgroup -o create -r "elm-server" -i 451 _elm-server
   sudo sysadminctl -addUser _elm-server -fullName "elm-server" -UID 451 -GID 451 -roleAccount
   id _elm-server
   ```

   `sysadminctl` は、作るのを断ったときも終了コード 0 で終わるので、`id` でアカウントを確かめる。次の内容と、すべてのアカウントが入っているグループが表示される。

   ```text
   uid=451(_elm-server) gid=451(_elm-server)
   ```

3. `elm-server`、`elm`、`root.pub.pem` のあるフォルダーで、`elm-server.json` を作る。

<!-- sample: samples/ElmServerService/macos/elm-server.json -->
```json
{
  "product": "acme-cad",
  "listen": "https://0.0.0.0:7070",
  "license": "/Library/Application Support/elm-server/server.elmlic",
  "dataDirectory": "/Library/Application Support/elm-server",
  "service": { "url": "https://licensing.example.com" },
  "trust": { "rootKeys": ["/usr/local/elm-server/root.pub.pem"] }
}
```

4. プログラム、設定、ルート鍵を、root だけが書き込める場所に置く。データフォルダーはアカウントを持ち主にして作り、ログのファイルは、root だけが書き込めるフォルダーの中に、アカウントを持ち主にして作る。

   ```shell
   sudo install -d -m 0755 /usr/local/elm-server /Library/Logs/elm-server
   sudo install -m 0755 elm-server elm /usr/local/elm-server/
   sudo install -m 0644 elm-server.json root.pub.pem /usr/local/elm-server/
   sudo install -d -o _elm-server -g _elm-server -m 0700 "/Library/Application Support/elm-server"
   sudo install -m 0640 -o _elm-server -g _elm-server /dev/null /Library/Logs/elm-server/elm-server.log
   ```

   launchd は、ログのファイルをアカウントの権限で開く。root だけが書き込めるフォルダーでは、launchd はファイルを作れず、サーバーが起動しない。そのため、ここでファイルを作っておく。

5. Linux と同じように、アカウントが読めるフォルダーで、`elm-server` と `elm` をアカウントで実行する。サーバーを一度起動してから、アクティベーションする。下のコマンドは、次のことをする。
   - `cd /` で、アカウントが読めるフォルダーに移る。
   - 2 行目で、サーバーを一度起動する。
   - 3 行目で、アクティベーションする。`elm` がライセンスキーを聞いてくる。
   - 最後の `cd -` で、ダウンロードしたファイルのあるフォルダーに戻る。

   ```shell
   cd /
   sudo -u _elm-server /usr/local/elm-server/elm-server --config /usr/local/elm-server/elm-server.json
   sudo -u _elm-server /usr/local/elm-server/elm server activate --product acme-cad --data "/Library/Application Support/elm-server" --trust /usr/local/elm-server/root.pub.pem --service https://licensing.example.com --license "/Library/Application Support/elm-server/server.elmlic"
   cd -
   ```

   - 2 行目は、インストール鍵を作ったあと、次の行を出して、終了コード 1 で止まる。

     ```text
     error: The server license '/Library/Application Support/elm-server/server.elmlic' does not exist.
     ```

   - 3 行目は、終了コード 0 で終わる。ライセンス ID、シーケンス番号 1、書き込んだパスと、サーバーが動いていないことを表示する。

6. ダウンロードしたファイルのあるフォルダーで、plist `elm-server.plist` を作る。

<!-- sample: samples/ElmServerService/elm-server.plist -->
```xml
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>Label</key>
  <string>elm-server</string>
  <key>ProgramArguments</key>
  <array>
    <string>/usr/local/elm-server/elm-server</string>
    <string>--config</string>
    <string>/usr/local/elm-server/elm-server.json</string>
  </array>
  <key>UserName</key>
  <string>_elm-server</string>
  <key>GroupName</key>
  <string>_elm-server</string>
  <key>RunAtLoad</key>
  <true/>
  <key>KeepAlive</key>
  <dict>
    <key>SuccessfulExit</key>
    <false/>
  </dict>
  <key>ExitTimeOut</key>
  <integer>60</integer>
  <key>StandardOutPath</key>
  <string>/Library/Logs/elm-server/elm-server.log</string>
  <key>StandardErrorPath</key>
  <string>/Library/Logs/elm-server/elm-server.log</string>
</dict>
</plist>
```

### plist を置く

7. plist を置き、サーバーを起動する。

   ```shell
   sudo install -m 0644 elm-server.plist /Library/LaunchDaemons/
   sudo launchctl bootstrap system /Library/LaunchDaemons/elm-server.plist
   ```

   `launchctl bootstrap` は、plist を読み込めたときは何も表示しない。

動いていることは、次のように確かめる。

- サーバーが待ち受けを始めると、ログに `server.started: listening on port 7070 …` の行が出る。`sudo tail /Library/Logs/elm-server/elm-server.log` で見られる。
- `sudo launchctl print system/elm-server` は、ジョブの状態、プロセス、最後の終了コードを表示する。
- サーバーそのものに問い合わせるには、`sudo -u _elm-server /usr/local/elm-server/elm server status --data "/Library/Application Support/elm-server"` を実行する。

あとで plist を変えるときは、次のようにする。

1. 先に `sudo launchctl bootout system/elm-server` で読み込みを外す。これでサーバーも止まる。
2. `launchctl bootstrap` でもう一度読み込む。

### plist の各キーの役割

- `RunAtLoad`: launchd は plist を読み込んだときにサーバーを起動する。そのため、マシンが起動するたびにも起動する。
- `KeepAlive` の `SuccessfulExit` が `false`: サーバーが 0 以外の終了コードで終わるか、シグナルで止められると、launchd はもう一度起動する。終了コード 0 で止まったときは起動しない。
  - launchd がプログラムを起動するのは、10 秒に 1 回までだ。
  - それより長く動いていたサーバーは、1 秒ほどで戻る。
  - それより早く止まったサーバーは、10 秒の残りが過ぎてから戻る。
- `ExitTimeOut` の 60: launchd は、サーバーが止まるのを 60 秒待ってから強制終了する。このキーがないと、launchd は自分の既定の時間しか待たない。macOS 26 ではそれが 5 秒で、停止にかかることがある時間より短い。
- `StandardOutPath` と `StandardErrorPath`: サーバーの運用ログ。上で作ったファイルだ。

## Windows

1. 「管理者として実行」で開いた PowerShell 7 で、`elm-server.exe`、`elm.exe`、`root.pub.pem` のあるフォルダーに、`elm-server.json` を作る。設定の中のパスでは、`\` を `\\` と書く。

<!-- sample: samples/ElmServerService/windows/elm-server.json -->
```json
{
  "product": "acme-cad",
  "listen": "https://0.0.0.0:7070",
  "license": "C:\\ProgramData\\elm-server\\server.elmlic",
  "dataDirectory": "C:\\ProgramData\\elm-server",
  "service": { "url": "https://licensing.example.com" },
  "trust": { "rootKeys": ["C:\\Program Files\\elm-server\\root.pub.pem"] }
}
```

2. 4 つのファイルを、管理者だけが書き込める `C:\Program Files\elm-server` に置く。

   ```powershell
   New-Item -ItemType Directory 'C:\Program Files\elm-server'
   Copy-Item elm-server.exe, elm.exe, elm-server.json, root.pub.pem 'C:\Program Files\elm-server'
   ```

3. サービスを登録する。アカウントを指定しないので、サービスは LocalSystem で動く。

   ```powershell
   New-Service -Name elm-server -BinaryPathName '"C:\Program Files\elm-server\elm-server.exe" --config "C:\Program Files\elm-server\elm-server.json"' -StartupType Automatic
   ```

4. サービスを一度起動して、データフォルダーとインストール鍵をサービスに作らせる。

   データフォルダーを自分で作ったり、先にターミナルで `elm-server` を実行したりしない。自分のアカウントが作ったフォルダーは、アクセスルールにそのアカウントが入るので、サービスはそのフォルダーを受け付けない（[elm-server の設定](../reference/server-configuration.md#windows-サービス)）。

   ```powershell
   Start-Service elm-server
   ```

   まだライセンスがないので、サービスはすぐに止まり、`Start-Service` はエラーを報告する。

5. 理由を読む。理由は、インストール鍵のサムプリントとマシンフィンガープリントとともに、Application のイベントログにイベント ID 50 として残る。

   ```powershell
   Get-WinEvent -FilterHashtable @{ LogName = 'Application'; ProviderName = 'elm-server'; Id = 50 } -MaxEvents 1 | Select-Object -ExpandProperty Message
   ```

   そのメッセージは次のように始まる。

   ```text
   error: The server license 'C:\ProgramData\elm-server\server.elmlic' does not exist.
   ```

6. 同じターミナルでサーバーをアクティベーションする。`elm` はライセンスキーを聞いてくる。ライセンス ID、シーケンス番号 1、書き込んだパスを表示したあと、終了コード 0 で終わる。

   ```powershell
   & 'C:\Program Files\elm-server\elm.exe' server activate --product acme-cad --data C:\ProgramData\elm-server --trust 'C:\Program Files\elm-server\root.pub.pem' --service https://licensing.example.com --license C:\ProgramData\elm-server\server.elmlic
   ```

7. サーバーがライセンスを持ったので、失敗したときにもう一度起動するようにサービスコントロールマネージャーに設定してから、サービスを起動する。

   ```powershell
   sc.exe failure elm-server reset= 86400 actions= restart/60000/restart/60000/restart/60000
   Start-Service elm-server
   ```

`sc.exe failure` は、次のように動く。

- 失敗のたびに、60 秒後にサービスを起動し直す。
- 3 回目より後の失敗では、最後の動作を繰り返す。
- 失敗がないまま 1 日（86,400 秒）が過ぎると、失敗の数を 0 から数え直す。
- 失敗とは、サーバーが停止を報告しないまま終わることだ。停止を報告してからエラーのコードで終わったサーバーは、起動し直さない。

このガイドでは、ライセンスを得たこの時点で初めて設定する。

動いていることは、次のように確かめる。

- サービスが動いているあいだ、`Get-Service elm-server` は `Running` を表示する。
- 運用ログは、Application のイベントログに、`Warning` 以上だけが書かれる（[ログ](../reference/logs.md#windows-サービスとしての-elm-server)）。そのため、既定では `server.started` の行はそこにない。
- サーバーそのものに問い合わせるには、`& 'C:\Program Files\elm-server\elm.exe' server status --data C:\ProgramData\elm-server` を実行する。

## サーバーを止めて記録を確かめる

サーバーは、サービスマネージャーで止め、起動し直す。

| | Linux | macOS | Windows |
| --- | --- | --- | --- |
| 止める | `sudo systemctl stop elm-server` | `sudo launchctl kill SIGTERM system/elm-server` | `Stop-Service elm-server` |
| 起動し直す | `sudo systemctl start elm-server` | `sudo launchctl kickstart system/elm-server` | `Start-Service elm-server` |

### 停止のときにサーバーがすること

サーバーは待ち受けをやめ、利用ログと借用の記録に `server.stopped` を書いて署名し、終了コード 0 で終わる。

- 処理中のリクエストがなければ、止まるまでの時間は記録を閉じる時間だけで、1 秒よりずっと短い。
- まだ処理しているリクエストがあれば、サーバーはそれが終わるのを最長 30 秒待つ。そのあと、まだ開いている接続を切って、さらに最長 1 秒待ってから記録を閉じる。合わせて、最長でおよそ 31 秒と、記録を閉じる時間になる。

それより長くかかるサーバーは、サービスマネージャーが終わらせる。

- systemd は、ユニットの `TimeoutStopSec`（60 秒）のあとで終わらせる。
- launchd は、plist の `ExitTimeOut`（60 秒）のあとで終わらせる。

Windows では、次のようになる。

- 30 秒を超える停止は 30 秒の時点で終わったと報告され、そのあとはいつプロセスが終わってもおかしくない。
- Windows のシャットダウンでは、`HKLM\SYSTEM\CurrentControlSet\Control` のレジストリ値 `WaitToKillServiceTimeout` の時間が過ぎると、サービスが終わらされることがある。その値は、次のコマンドでミリ秒の単位で表示できる（[elm-server の設定](../reference/server-configuration.md#windows-サービス)）。

  ```powershell
  Get-ItemProperty HKLM:\SYSTEM\CurrentControlSet\Control -Name WaitToKillServiceTimeout
  ```

こうして終わらされたサーバーは、`server.stopped` を書いていないことがある。そのときは次の起動が、クラッシュのあとと同じく、前の実行のリースを待つ（[フローティングライセンス](../explanation/floating-licenses.md)）。直すものはない。

Linux と macOS での停止を図に示す。

```mermaid
flowchart TD
    S["サービスマネージャーがサーバーを止める"] --> L["サーバーは待ち受けをやめる"]
    L --> Q{"まだ処理しているリクエストがあるか"}
    Q -- "いいえ" --> C["利用ログと借用の記録に server.stopped を書いて署名し、終了コード 0 で終わる"]
    Q -- "はい" --> W["それが終わるのを最長 30 秒待ち、まだ開いている接続を切って、さらに最長 1 秒待つ"]
    W --> C
    S -. "停止全体が TimeoutStopSec か ExitTimeOut（60 秒）より長くかかる" .-> E["サービスマネージャーがサーバーを終わらせる。server.stopped を書いていないことがある"]
    E --> N["次の起動は、クラッシュのあとと同じく、前の実行のリースを待つ"]
```

### 記録を確かめる

記録を閉じたことを確かめるには、データフォルダーの最新の利用ログのファイル（一覧で最後の `usage-<UTC time>.jsonl` の名前）の、最後の 2 行を読む。

- 1 行目は `server.stopped` の行になる。
- 最後の行は、その署名である `auth` の行になる。

そうでなければ、上のとおり、サーバーは記録を閉じる前に終わらされている。

- Linux では、次のようにする。

  ```shell
  sudo ls /var/lib/elm-server
  sudo tail -n 2 /var/lib/elm-server/usage-<UTC time>.jsonl
  ```

- macOS では、同じコマンドで、フォルダーを引用符で囲んだ `"/Library/Application Support/elm-server"` にする。
- Windows では、PowerShell で次のように打つ。

  ```powershell
  Get-ChildItem C:\ProgramData\elm-server\usage-*.jsonl | Sort-Object Name | Select-Object -Last 1 | Get-Content -Tail 2
  ```

ログ全体は、[利用ログを検証する](verify-the-usage-log.md)の手順で確かめる。そのページの `elm` のコマンドは、上のパスで、サービスのアカウント（Windows では「管理者として実行」で開いた PowerShell）で実行する。

サーバーが止まっているあいだは、新しいほうのファイルを削除したり、最新のファイルを署名の行の直後で切り詰めたりしても跡が残らない。そのため、ログのコピーを取っておくなら、最新のファイルもコピーする（[書き終えたファイルのコピーを取っておく](verify-the-usage-log.md#書き終えたファイルのコピーを取っておく)）。

## 運用ログを回す

サーバーは、動いているあいだずっと運用ログを書く（[ログ](../reference/logs.md)）。

- Linux と macOS では、次のようになる。
  - `Information` 以上のレベルのエントリーを、リクエストごとのエントリーも含めて書く。
  - それを標準出力に書き、サービスマネージャーが受け取る。
  - macOS では、launchd がサーバーを起動するときにログのファイルを開き、次の起動まで、そのファイルが開き直されることはない。
- Windows では、`Warning` 以上のエントリーを Application のイベントログに書く。

ログが際限なく大きくならないようにする方法は、サービスマネージャーごとに違う。

**Linux。** ジャーナルは journald が管理し、回す。ユニットに足すものはない。ジャーナルが使う容量と、エントリーを残す期間は、`/etc/systemd/journald.conf` で設定する（[journald.conf(5)](https://www.freedesktop.org/software/systemd/man/latest/journald.conf.html)）。

- 容量: 既定では、ジャーナルが使うのはファイルシステムの 10% までで、4 GiB を超えない（`SystemMaxUse=`）。それに収めるため、アーカイブ済みのファイルを古いものから消す。
- 期間: エントリーを残す期間に決まりはない（`MaxRetentionSec=0`）。
- 行の数: journald は、1 つのサービスが一定の時間に書ける行の数も制限する。
  - 既定では 30 秒に 10,000 行（`RateLimitBurst=` と `RateLimitIntervalSec=`）で、ジャーナルに使える空き容量に応じて大きくなる係数を掛ける（その表は journald.conf(5) にある）。
  - 上限を超えた行は、30 秒が過ぎるまで捨てられ、捨てた行の数を書いた行が残る。

ディストリビューションが既定を変えていることもある。

- `systemd-analyze cat-config systemd/journald.conf` で、今効いている設定を見られる。
- `sudo journalctl --disk-usage` で、今ジャーナルが使っている容量を見られる。

設定を変えたら、`sudo systemctl restart systemd-journald` を実行する。

**macOS。** サーバーを動かしたまま、ログのファイルをコピーしてから空に切り詰める launchd のジョブを、もう 1 つ置いて回す。

ファイルを別の場所に動かす回し方は、ここでは使えない。

- サーバーは、どこに動かされても開いているファイルに書き続け、それは起動し直すまで変わらない。
- 起動し直すと、サーバーは、動いているアプリのリースを再登録するあいだ、新しいリースを断る（[フローティングライセンス](../explanation/floating-licenses.md)）。この期間（リースの再登録の期間）の長さは次のとおりだ。
  - ふつうは、サーバーライセンスのリースの長さ（既定のポリシーでは 10 分）。
  - 前の実行のリースがもっとあとまで有効でありうるときは、それより長い。
  - すべてのシートのリースが再登録されれば、それより短い。

切り詰める形が使えるのは、launchd がログのファイルを追記で開くからだ。切り詰めたあと、サーバーの次の行はファイルの先頭に書かれる。

1. ダウンロードしたファイルのあるフォルダーで、ジョブの plist `elm-server-log.plist` を作る。

<!-- sample: samples/ElmServerService/macos/elm-server-log.plist -->
```xml
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>Label</key>
  <string>elm-server-log</string>
  <key>ProgramArguments</key>
  <array>
    <string>/bin/sh</string>
    <string>-c</string>
    <string>log=/Library/Logs/elm-server/elm-server.log; [ "$(stat -f %z "$log")" -ge 10485760 ] || exit 0; for i in 5 4 3 2 1 0; do [ ! -f "$log.$i" ] || mv -f "$log.$i" "$log.$((i + 1))"; done; cp -p "$log" "$log.0" &amp;&amp; : &gt; "$log"</string>
  </array>
  <key>StartInterval</key>
  <integer>600</integer>
</dict>
</plist>
```

launchd は、600 秒ごとにこのコマンドを root で実行する。ログのファイルが 10,485,760 バイト（10 MiB）以上なら、コマンドは次のことをする。

- コピーの `elm-server.log.0` から `.5` の番号を 1 つずつ上げる。いちばん古い `.6` は置き換わる。
- ログのファイルを、持ち主とモードごと `elm-server.log.0` にコピーする。
- ログのファイルを空に切り詰める。

ログが大きくなりうる大きさは、次のとおりだ。

- 確かめるのは 600 秒に 1 回なので、ログのファイルと 7 つのコピーの 8 つのファイルは、それぞれ、10 MiB に、サーバーが 600 秒に書く分を足した大きさまで大きくなりうる。
- そのため、ログが使うのは、およそ 80 MiB に、600 秒に書く分の 8 倍を足した大きさまでだ。

コピーしてから切り詰めるまでにサーバーが書いた行は失われる。macOS 26 で、1 ミリ秒ごとに 1 行を書くプログラムで試した結果は次のとおりだ。

| ログのファイル | 回した回数 | 失われた行 |
| --- | --- | --- |
| 小さなファイル（回す大きさを 1 バイトにした） | 20 | 17 回は 0 行、3 回は 1 行 |
| ジョブが回すときと同じ 10 MiB | 10 | 5 回は 0 行、3 回は 1 行か 2 行、2 回は 6 行 |

2. plist を root だけが書き込める場所に置き、読み込む。

   ```shell
   sudo install -m 0644 elm-server-log.plist /Library/LaunchDaemons/
   sudo launchctl bootstrap system /Library/LaunchDaemons/elm-server-log.plist
   ```

このジョブは、読み込んだときには動かず、そのあと 600 秒ごとに動く。今すぐジョブに確かめさせるには、`sudo launchctl kickstart system/elm-server-log` を実行する。このときも、ファイルが 10 MiB 以上のときだけ回す。

ログのファイルそのものは、動かしたり消したりしない。root だけが書き込めるフォルダーでは launchd がファイルを作り直せないので、次にサーバーを起動しようとしても起動せず、`sudo launchctl print system/elm-server` には `last exit code = 78: EX_CONFIG` が出る。

**Windows。** Application のイベントログの最大の大きさと、いっぱいになったときの扱いは、イベントログの設定で決まる。`wevtutil gl Application` がそれを表示する（[wevtutil](https://learn.microsoft.com/windows-server/administration/windows-commands/wevtutil)）。

- `maxSize`: 最大の大きさ（バイト。ある Windows 11 のマシンでは 20,971,520）。
- `retention`: `false` なら、新しいイベントがいちばん古いイベントを上書きする。`true` なら、古いイベントを残して新しいイベントを捨てる。

管理者は、`wevtutil sl Application /ms:<bytes>` で最大の大きさを変えられる。

## サーバーが止まり続けるとき

ライセンスの期限が切れた、設定が間違っているなど、サーバーが起動できないときは、`error:` で始まる 1 行を書いて、終了コード 1 か 2 で終わる。

そのときサービスマネージャーがすることは、次のとおりだ。

| OS | 起きること | `error:` の行がある場所 |
| --- | --- | --- |
| Linux | systemd はこれを失敗とみなしてサーバーをもう一度起動し、サーバーはまた止まる。5 秒ごとに繰り返す。 | ジャーナル（`sudo journalctl -u elm-server`） |
| macOS | launchd はこれを失敗とみなしてサーバーをもう一度起動し、サーバーはまた止まる。10 秒ごとに繰り返す。 | `/Library/Logs/elm-server/elm-server.log` |
| Windows | 下の 2 つの場合がある。 | Application のイベントログのイベント ID 50 |

Windows では、次のようになる。

- サーバーが待ち受けを始める前に止まる起動では、`Start-Service` がエラーを報告する。
- そのあとで止まる起動もある。
  - サーバーがアドレスで待ち受けられないとき。
  - TLS 証明書の中間 CA の確認に失敗したとき。

  このとき、サービスはいったん実行中になってから、停止を報告せずに終わる。`sc.exe failure` は、これを失敗とみなす。

すること:

1. サービスを止める。
2. 原因を直す。
3. もう一度起動する。

ライセンスの期限が切れたときは、次のページを参照する。

- [サーバーライセンスを更新する](renew-a-server-license.md)。
- ベンダーのサービスから更新するライセンスなら、[elm-service でサーバーライセンスをアクティベーションする](activate-a-server-license-with-elm-service.md)。

## サービスを取り除く

- Linux では、次のようにする。

  ```shell
  sudo systemctl disable --now elm-server
  sudo rm /etc/systemd/system/elm-server.service
  sudo systemctl daemon-reload
  ```

- macOS では、次のようにする。

  ```shell
  sudo launchctl bootout system/elm-server
  sudo launchctl bootout system/elm-server-log
  sudo rm /Library/LaunchDaemons/elm-server.plist /Library/LaunchDaemons/elm-server-log.plist
  ```

- Windows では、次のようにする。

  ```powershell
  Stop-Service elm-server
  sc.exe delete elm-server
  ```

データフォルダーには、サーバーのインストール鍵とライセンスが残っている。

- アクティベーションが要らなくなったときだけ削除する。
- サーバーを `elm-service` でアクティベーションしたなら、先に、サービスのアカウント（Windows では「管理者として実行」で開いた PowerShell）で `elm server deactivate` を実行して、アクティベーションを解除する（[オフラインでアクティベーションし、サーバーを移す](activate-a-server-license-with-elm-service.md#オフラインでアクティベーションしサーバーを移す)）。
