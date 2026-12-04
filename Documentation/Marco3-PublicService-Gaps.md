# Marco 3 — Lacunas e Roadmap para Serviço Online Público (Trabalho Futuro)

Este documento mapeia o que falta para evoluir o **CapsuleLab** dos **Marcos 1 e 2** (laboratório validado e sessões privadas pela internet em [Guia-Sessao-Privada](Guia-Sessao-Privada.md)) até o **Marco 3**: um serviço público seguro com cidades hub, expedições instanciadas PvPvE e escala de **20–50+ jogadores por mapa**, conforme a visão descrita em [ProductVision](ProductVision.md).

> [!IMPORTANT]
> **Escopo:** Nenhuma funcionalidade de Marco 3 foi implementada nesta run. O estado atual suporta sessões privadas entre pessoas conhecidas sem proteção contra atacantes anônimos em larga escala.

---

## 1. Matriz Comparativa: Marco 2 (Atual) vs Marco 3 (Serviço Público)

| Domínio | Estado Atual (Marco 2) | Requisito para Serviço Público (Marco 3) | Complexidade / Risco |
| --- | --- | --- | --- |
| **Autenticação e Admissão** | Token compartilhado em `server-config.json` + comparação SHA-256 em tempo constante (`LocalLabAuthenticator`). | Contas reais / OIDC / tickets assinados de curta duração (`Ed25519` / JWT) emitidos por serviço de identidade antes do handshake UDP; proteção contra replay de pacote. | Alto |
| **Segurança de Borda / Anti-DDoS** | Socket UDP direto exposto no host/VPS sem mitigação de flood ou amplificação. | Proxies UDP / edge scrubbing, tokens de cookie pré-handshake contra spoofing de IP, rate limiting por IP/conta e isolamento de processos por instância. | Muito Alto |
| **NAT Traversal / Rede** | Port Forwarding manual ou Tailscale/ZeroTier; diagnóstico claro de timeout/CGNAT. | Relay gerenciado / STUN+TURN ou provedor de servidores em nuvem (Edgegap, AWS GameLift, Agones, Steam Datagram Relay) para conectar 100% dos usuários atrás de CGNAT sem VPN. | Médio–Alto |
| **Orquestração e Matchmaking** | Uma instância fixa (`ControllerLab.unity`) por servidor iniciado manualmente. | Serviço de controle (matchmaker + alocador de containers/VMs), filas por região, limite de poder de grupo, portais entre cidades seguras e mapas de expedição instanciados. | Muito Alto |
| **Persistência e Economia** | Estado volátil em memória durante a sessão; zero inventário/extrato em disco. | Banco transacional autoritativo (inventário, stash, moedas, loot extraído), reserva otimista / locks contra *duplication exploits* entre instâncias. | Muito Alto |
| **Escala (`20–50+` jogadores) e AOI** | `MaxPlayers = 30`, replicação global na arena única sem *Area of Interest* espacial. | AOI espacial (*spatial grid* / relevância no `VisibilityRules` e `NetworkMirror`), particionamento de consultas físicas e orçamento estrito de CPU/rede por tick (`16.67 ms` em `60 Hz`). | Alto |
| **Observabilidade e Anti-Cheat** | CSV/JSON local (`InputPipelineJournal`, `TestResults/`) e HUD `F1` local. | Coleta centralizada de métricas (OpenTelemetry/Prometheus), replay forense de alertas de sanidade (`AuthorityIngressAudit`), heurísticas de combate/movimento e banimentos auditáveis. | Alto |

---

## 2. Sequência Recomendada de Ataque Pós-Marco 2

1. **Concluir experimento S4-a (`60 FPS` incluso)** em [S4-a-Controlled-Experiment](S4-a-Controlled-Experiment.md) antes de escalar jogadores por instância, confirmando folga de CPU/RAM (`>= 768 MiB` livres) e calibração da janela de inputs sob jitter/perda.
2. **Desacoplar `Backend Auth / Matchmaker` do servidor de jogo:** `LocalLabAuthenticator` passa a validar um ticket assinado contendo `(accountId, instanceId, expiresAt, role)` em vez de segredo compartilhado estático.
3. **Introduzir AOI espacial por distrito/chunk:** limitar deltas de transform/combate em `PurrNet` / `PurrDiction` aos vizinhos relevantes antes de abrir servidores de 40–50 jogadores em mapas grandes de expedição.
4. **Provisionamento efêmero e Relay:** subir containers dedicados Linux (`StandaloneLinux64` headless) atrás de edge/orquestrador com saúde via saída estruturada (`[CapsuleServer] Ready` + métricas periódicas).
5. **Persistência atômica de extração:** commits idempotentes apenas quando o servidor autoritativo conclui a extração na zona segura.
