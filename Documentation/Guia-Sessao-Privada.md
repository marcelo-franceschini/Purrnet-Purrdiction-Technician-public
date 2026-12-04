# Guia de Sessão Privada pela Internet (Windows e Linux)

Este guia explica passo a passo como baixar o **CapsuleLab**, hospedar uma partida privada com amigos pela internet (seja pelo menu do jogo ou com servidor dedicado) e diagnosticar problemas comuns de rede entre **Windows** e **Linux** (Marco 2).

> [!NOTE]
> Este guia cobre sessões privadas entre pessoas conhecidas (IP direto, Port Forwarding ou VPN mesh como Tailscale/ZeroTier). Recursos de serviço público (matchmaking, contas, DDoS, persistência e lobby) pertencem ao Marco 3 ([Marco3-PublicService-Gaps](Marco3-PublicService-Gaps.md)).

---

## 1. Baixar os Pacotes Oficiais e Conferir Integridade

1. Baixe a release desejada na página **Releases** do repositório no GitHub:
   - **Windows (x64 portátil):** `CapsuleLab-win64-client-vX.Y.Z.zip` (para jogar ou hospedar no modo Host) e, opcionalmente, `CapsuleLab-win64-server-vX.Y.Z.zip` (servidor dedicado).
   - **Linux (x86_64):**
     - `CapsuleLab-linux-x86_64-client-vX.Y.Z.AppImage` (ou `.tar.gz`);
     - `CapsuleLab-linux-x86_64-server-vX.Y.Z.AppImage` (ou `.tar.gz`).
   - **Checksums:** baixe também `SHA256SUMS.txt`.
2. Confira a integridade antes de executar:
   - **Linux:**
     ```bash
     sha256sum -c --ignore-missing SHA256SUMS.txt
     chmod +x CapsuleLab-linux-x86_64-*.AppImage
     ```
     *Nota:* Em distribuições sem `libfuse2`, execute o `.AppImage` com:
     ```bash
     ./CapsuleLab-linux-x86_64-client-vX.Y.Z.AppImage --appimage-extract-and-run
     ```
   - **Windows (PowerShell):**
     ```powershell
     Get-FileHash .\CapsuleLab-win64-client-vX.Y.Z.zip -Algorithm SHA256
     ```
     Compare o hash exibido com a linha correspondente dentro de `SHA256SUMS.txt` e extraia o `.zip`.

---

## 2. Opção A — Modo Mais Simples: Host Pelo Próprio Jogo (1 Pessoa Hospeda e Joga)

1. Abra o cliente (`CapsuleLab.exe` / `start-client.bat` no Windows, ou `.AppImage` / `start-client.sh` no Linux). O jogo abre em janela `1280×720` redimensionável diretamente no painel **SESSÃO MULTIPLAYER / ONLINE**.
2. Em **HOSPEDAR (CLIENTE + SERVIDOR)**:
   - **Porta UDP:** mantenha `5000` (ou outra porta entre `1024` e `65535`).
   - **Máx. jogadores:** padrão `30` (entre `1` e `30`).
   - **Token / senha (opcional, mas fortemente recomendado para internet):** defina uma senha curta da sessão.
   - Marque **Permitir Internet (`PrivateInternet` — aceita IPs externos)**.
3. Clique em **Iniciar Host**.
   - Se a porta `5000` já estiver ocupada, o painel avisará imediatamente. Troque a porta (ex.: `5001`) e tente de novo.

### Como os Amigos Entram

1. Abrindo o cliente, em **ENTRAR EM SESSÃO REMOTA**:
   - **IP / domínio / IP VPN:** cole o IP público (ou domínio, ou IP Tailscale/ZeroTier `100.x.y.z`) informado pelo host. Se informar `ip:porta`, a porta é detectada automaticamente.
   - **Porta UDP:** a mesma porta usada pelo host (ex.: `5000`).
   - **Token / senha:** exatamente o mesmo token definido pelo host.
2. Clique em **Conectar**.
3. Caso caia ou erre a senha, clique no botão **Sessão** (canto superior direito), corrija e clique em **Reconectar**.

---

## 3. Opção B — Servidor Dedicado (Sem Janela Gráfica / VPS / Máquina Secundária)

Ideal quando um computador, mini-PC ou VPS fica ligado só para hospedar.

1. Extraia o pacote `server` (`CapsuleLab-win64-server-vX.Y.Z.zip` ou `CapsuleLab-linux-x86_64-server-vX.Y.Z.tar.gz` / `.AppImage`).
2. Copie `server-config.example.json` (incluso no pacote e na raiz do repositório) para **`server-config.json`** na mesma pasta do executável (ou ao lado do `.AppImage`) e edite:

```json
{
  "mode": "PrivateInternet",
  "bindAddress": "0.0.0.0",
  "remoteAddress": "127.0.0.1",
  "port": 5000,
  "maxPlayers": 30,
  "sessionName": "Sessao Privada da Equipe",
  "token": "SUA-SENHA-FORTE-AQUI",
  "tokenSha256": "",
  "allowInternet": true,
  "timeoutSeconds": 10
}
```

> [!TIP]
> **Não quer guardar senha em texto puro no servidor?** Gere o hash SHA-256 com `printf %s 'sua-senha' | sha256sum` (ou `(Get-FileHash ...)` / SHA-256 UTF-8 sem quebra de linha), preencha `"tokenSha256"` com os 64 caracteres hexadecimais e deixe `"token": ""`. Os jogadores continuam digitando a senha normal na UI ou em `-token`.

3. Inicie o servidor:
   - **Windows:** execute `start-server.bat` (ou `CapsuleLab.exe -batchmode -nographics -server -config server-config.json`).
   - **Linux:** execute `./start-server.sh` (ou `./CapsuleLab-linux-x86_64-server-vX.Y.Z.AppImage --appimage-extract-and-run -config ./server-config.json`).
4. Flags CLI opcionais que sobrescrevem o `server-config.json`:
   - `-server` / `-host` / `-connect <ip-ou-dominio>`
   - `-port <1..65535>`
   - `-allowInternet` (`true` / `false`)
   - `-maxPlayers <1..30>`
   - `-sessionName "<nome>"`
   - `-token "<segredo>"`
   - `-timeout <segundos>`
   - `-config <caminho-para-json>`
5. O servidor imprime no terminal um banner com versão, protocolo (`10`), modo (`PrivateInternet`), porta e `tokenConfigured=True/False` (**nunca** imprime o segredo real) e aceita `Ctrl+C` (`SIGINT`) / `SIGTERM` com encerramento limpo.

---

## 4. Rede Doméstica: Firewall, Port Forwarding e CGNAT

Como o jogo usa **UDP puro** (`UDPTransport`), tráfego externo só chega até o host se **o firewall local e o roteador** permitirem pacotes UDP na porta escolhida (padrão **`5000/udp`**). **Não há UPnP nem STUN/TURN embutidos nesta versão.**

### Passo 1 — Liberar UDP no Firewall do Host

- **Windows (PowerShell como Administrador):**
  ```powershell
  New-NetFirewallRule -DisplayName "CapsuleLab Server UDP 5000" -Direction Inbound -Protocol UDP -LocalPort 5000 -Action Allow
  ```
- **Linux (`ufw`):**
  ```bash
  sudo ufw allow 5000/udp
  ```
- **Linux (`firewalld`):**
  ```bash
  sudo firewall-cmd --add-port=5000/udp --permanent && sudo firewall-cmd --reload
  ```

### Passo 2 — Port Forwarding no Roteador (Host em Casa)

1. Descubra o IP privado da máquina host na rede local:
   - Windows: `ipconfig` -> procure *Endereço IPv4* (ex.: `192.168.1.50`).
   - Linux: `ip -4 addr` -> procure `192.168.x.y` ou `10.x.y.z`.
2. Acesse o painel do roteador no navegador (geralmente `http://192.168.0.1` ou `http://192.168.1.1`).
3. Abra a seção **Encaminhamento de Portas / Port Forwarding / Servidor Virtual**.
4. Crie a regra:
   - **Protocolo:** `UDP` (ou `TCP/UDP` se não houver opção separada; nunca apenas `TCP`).
   - **Porta externa / interna:** `5000` (ou a porta configurada).
   - **IP de destino (LAN):** o IPv4 local da máquina host.

### Passo 3 — Como Detectar CGNAT (Quando Port Forwarding Não Funciona)

Muitos provedores residenciais usam **CGNAT** (compartilhamento de IPv4 entre vários clientes): nesse caso, seu roteador **não recebe** um IPv4 público real e nenhum redirecionamento de porta alcança sua casa pela internet.

Como verificar em 10 segundos:
1. Veja qual IPv4 aparece na página de **Status WAN / Internet** dentro do seu roteador.
2. Consulte seu IP externo em um navegador ou terminal (`curl -4 ifconfig.me`).
3. Se o IP da WAN do roteador começar com **`100.64.x.x` – `100.127.x.x`** (ou `10.x.x.x` / `192.168.x.x`), **ou for diferente** do IP público exibido no navegador, você está atrás de **CGNAT** (ou duplo NAT atrás do modem da operadora em modo roteador).

---

## 5. Alternativa Sem Abrir Porta no Roteador: Tailscale ou ZeroTier (2 Minutos)

Se você estiver em **CGNAT**, rede universitária, Wi-Fi restrito ou apenas não quiser mexer no roteador, use uma rede privada ponto a ponto gratuita (**Tailscale** ou **ZeroTier**):

### Com Tailscale
1. Host e amigos instalam o **Tailscale** ([tailscale.com/download](https://tailscale.com/download)) em Windows ou Linux e fazem login.
2. Para convidar amigos com conta própria: no painel do Tailscale do host, compartilhe apenas a máquina host (*Share machine*) com o e-mail dos amigos (ou use uma mesma tailnet do grupo).
3. No computador host, copie o **IP Tailscale (`100.x.y.z`)** mostrado pelo cliente Tailscale (`tailscale ip -4` no terminal).
4. Inicie o Host no **CapsuleLab** normalmente (marcando **Permitir Internet (`PrivateInternet`)** e definindo um **Token**).
5. Os amigos digitam esse IP **`100.x.y.z`** e a porta **`5000`** no campo *Conectar*. Pronto: atravessa CGNAT por UDP direto sem configurar roteador!

### Com ZeroTier
1. Crie uma rede privada gratuita em [my.zerotier.com](https://my.zerotier.com) e anote o **Network ID** (16 caracteres).
2. Host e amigos entram na rede (`zerotier-cli join <ID>` ou app gráfico) e são autorizados pelo criador no painel web.
3. Cada amigo conecta usando o **IP gerenciado** atribuído ao host no painel do ZeroTier.

---

## 6. Solução de Problemas (Troubleshooting)

| Mensagem / Sintoma | Causa Provável | Como Resolver |
| --- | --- | --- |
| `Porta UDP XXXX ja esta em uso` | Já existe outra instância do jogo/servidor ou outro app usando a porta UDP. | Feche a janela anterior ou troque a porta (ex.: `5001`). |
| `Nao foi possivel resolver o endereco '...' (erro DNS)` | Erro de digitação no domínio, falha temporária de DNS ou falta de internet. | Confira o hostname ou use o IPv4 numérico direto. |
| `Tempo esgotado / Nao foi possivel conectar ... via UDP` | Host não iniciou, IP errado, firewall bloqueando UDP, Port Forwarding ausente ou CGNAT. | Verifique firewall UDP no host, teste localmente em `127.0.0.1`, confira CGNAT ou use Tailscale/ZeroTier. |
| `Conexao recusada` — `LocalOnly` | O host/servidor está em modo `Lab Local` (`127.0.0.1`). | Peça ao host para marcar **Permitir Internet (`PrivateInternet`)** ou ativar `"allowInternet": true` no `server-config.json`. |
| `Conexao recusada` — `InvalidToken` | Token/senha errada ou não informada pelo cliente. | Confira o token exato (diferencia maiúsculas/minúsculas). |
| `Conexao recusada` — `ServerFull` | Limite `maxPlayers` do servidor atingido. | Aguarde vaga ou aumente `maxPlayers` (até `30`). |
| `Conexao recusada` — `Protocol` / `Configuration` / `Content` | Versões diferentes entre cliente e servidor. | Baixe exatamente a mesma tag/release (`vX.Y.Z`) em ambos os lados. |
| Controles / Gamepad não respondem | O leitor atual (`CapsuleInputReader`) suporta **apenas Teclado + Mouse** (WASD, Shift, Espaço, Ctrl, 1–6, LMB). | Utilize teclado + mouse. Se suporte a gamepad for adicionado futuramente via `Unity.InputSystem`, valide separadamente em Linux (`evdev`/`SDL`) e Windows (`XInput`), garantindo foco e bloqueio por `LabUiInput.KeyboardBlocked`. |

---

## 7. Auditoria de Compatibilidade Cross-OS (`Windows ↔ Linux`, `F3-T6`)

### Evidências Verificadas por Análise Estática no Repositório

1. **Contrato de Rede e Determinismo Numérico:**
   - `ControllerContract.Fingerprint` ([ControllerContract.cs](../Assets/Game/Runtime/ControllerContract.cs)) formata constantes com `FormattableString.Invariant(...)` e SHA-256 UTF-8; `ControllerContract.Release` (`0.2.7`) **não** entra no hash de `Fingerprint`, garantindo paridade entre Windows x64 e Linux x86_64 mesmo sob locales diferentes (`pt_BR`, `en_US`).
   - `CombatContract.Identity` e `ControllerContract.Protocol` (`10`) são idênticos entre cliente/servidor Windows Mono e Linux Mono.
   - `LabAdmission` (`IPackedAuto`) e `LabDenial : byte` usam tipos primitivos explícitos (`ushort`, `byte`, `string`), sem structs dependentes de alinhamento de SO.
2. **Transporte UDP (`UDPTransport` / PurrNet 1.25.0):**
   - A cena `ControllerLab.unity` serializa `_useNativeSockets: 1` e `_adaptToEdgegap: 1`, já comprovados em smoke Linux em [0001-PatchedPurrDiction](Decisions/0001-PatchedPurrDiction.md) e nos runners de [BuildAndValidation](BuildAndValidation.md). Em containers fora do Edgegap, `_adaptToEdgegap` não encontra variáveis `ARBITRIUM_*` e permanece inerte.
   - `SessionConfig.ResolveEndpoint` prioriza endereços **IPv4 (`InterNetwork`)** antes de IPv6 (`InterNetworkV6`) quando o DNS retorna múltiplos registros, e normaliza IPv4-mapped IPv6 (`::ffff:x.x.x.x`), evitando falhas assimétricas comuns quando um host Windows abre apenas encaminhamento IPv4 e o cliente Linux resolve IPv6 primeiro.
3. **Alinhamento de Janela, Headless e Backends:**
   - Ambas plataformas usam scripting **Mono** (`PlayerSettings`), `.NET Standard 2.1`, clock monotônico cross-OS ([SmokeMonotonicClock.cs](../Assets/Game/Runtime/Combat/SmokeMonotonicClock.cs): QPC no Windows, `CLOCK_MONOTONIC` no Linux) e encerramento limpo em servidor dedicado (`Application.quitting` + `Console.CancelKeyPress`).
   - Validações estáticas completas de admissão, DNS, token em tempo constante e conflito real de porta UDP residem em [SessionNetworkChecks.cs](../Assets/Game/Editor/SessionNetworkChecks.cs).

### Matriz de Validação Real Pendente (2 Redes Distintas + Cross-OS)

| Cenário | Ambiente Necessário | Comando / Ação | Critério de Aprovação | Evidência a Arquivar |
| --- | --- | --- | --- | --- |
| Windows Cliente ↔ Linux Servidor | Linux (servidor release) + Windows (cliente release) em 2 redes distintas (ou Tailscale/port forwarding) | Linux: `./start-server.sh -config ./server-config.json`; Windows: `CapsuleLab.exe` -> painel Sessão -> Conectar `<ip>:5000` + token | Admissão sem `Protocol`/`Configuration`/`Content`, movimentação + ataque + dano verificado no alvo sem timeouts/drops | Logs `server.log`, `client.log`, screenshot do HUD conectado e resumo no PR/Status |
| Linux Cliente ↔ Windows Servidor | Windows (host ou servidor release) + Linux (cliente release) em 2 redes distintas | Windows: `start-server.bat` ou Host na UI; Linux: `.AppImage --appimage-extract-and-run` -> Conectar `<ip>:5000` + token | Mesmos critérios: troca de pacotes bidirecional estável, token inválido recusado (`InvalidToken`), limite `maxPlayers` respeitado | Logs cliente/servidor + hash dos artefatos usados (`SHA256SUMS.txt`) |
