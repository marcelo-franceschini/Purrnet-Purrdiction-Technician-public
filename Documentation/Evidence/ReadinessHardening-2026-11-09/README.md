# Evidência da implementação de prontidão

Campanha iniciada em 2026-11-09, com interação final e conferência dos Editors em 2026-11-10 UTC. **Resultado geral: INCOMPLETE. Não há aprovação de produção.**

Fonte executada: `8a667979cfac7ccdcf33ea571f8cfbb5527df881`. Digest de Assets, Scripts, ProjectSettings e dependências cobertas: `7dfcf91d5dc3d864bfcff539f3fbbe6a0c8242c18284ab89f1eb2caf58970461`. Plataforma: Windows x64 Mono, Unity 6000.6.8f1; laboratório local restrito a loopback e sem PvP. Commits documentais posteriores não representam outra fonte executada.

## Como conferir

- [assessment.json](assessment.json) resume identidade, resultados, métricas, observações e pendências.
- [manifest.json](manifest.json) contém tamanho e SHA-256 do arquivo e de cada entrada. As 1.179 entradas foram relidas do ZIP e conferidas individualmente por tamanho/hash após a criação.
- [evidence.zip](evidence.zip) conserva os relatórios originais, journals, amostras e capturas selecionadas. Não contém players executáveis, Library, credenciais, conversas ou logs brutos de Editor/licença. Os arquivos `.exe`/`.dll` de 5–7 bytes nos controles são fixtures de integridade, sem código executável.

O arquivo usa Git LFS, conforme a regra já existente para evidências. Em um checkout sem os objetos LFS, execute `git lfs pull --include="Documentation/Evidence/ReadinessHardening-2026-11-09/evidence.zip"` antes de conferir seu SHA-256.

O ZIP tem estas raízes:

| Raiz | Conteúdo e interpretação |
| --- | --- |
| `ci/` | 525 arquivos baixados do workflow: nove XMLs/1.770 casos, controles dos verificadores, manifests e cenários funcionais. Os XMLs têm os mesmos hashes dos relatórios locais. Controles negativos contêm dados deliberadamente inválidos; seus arquivos de erro não significam falhas inesperadas do jogo |
| `campaign/observer-off`, `observer-on` | Controle pareado com dois clientes, 120 s, burst e 15 FPS; 525/525 e 526/526; 4,32% de overhead médio forward nesta comparação |
| `campaign/recovery-traced` | Blackout deliberado de 2 s e churn/reconexão: 535 emitidos, 532 aceitos, três ausências; DIAGNOSTIC, sem qualificação lossless |
| `campaign/progression-8`, `progression-16` | Uma execução baseline de 120 s por população: 2.089/2.089 e 4.173/4.173, com orçamentos aprovados |
| `campaign/progression-30` | Tentativa INCOMPLETE: piso de RAM durante admissão, antes da medição. Preserva também o erro secundário de journal final ausente |
| `campaign/rendered-*` | Capturas selecionadas, logs de runtime e recibos das sessões comuns. Tentativas anteriores sem exit code não são convertidas em encerramento aprovado |
| `editor-and-integrity/` | Estados/counters de Console, comparação dos Packages, identidade final e a entrada de erro causada pelo comando de inspeção antes do reset |

Os recibos originais podem conter caminhos absolutos do ambiente de coleta. Eles são proveniência histórica; os scripts mantidos usam parâmetros e não exigem esses caminhos. Os logs completos de Editor ficam somente na área local ignorada, pois podem incluir informações de licença. O inventário não declara retenção dos logs batch antigos que foram sobrescritos nas primeiras tentativas.

## Resultados e limites

O [workflow Unity final](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/actions/runs/42714809301) passou: 1.770 casos, quatro builds, inspeção comum, movimento/lifecycle, 30 cenários de autoridade e negação real não loopback local, combate baseline/impaired, duas matrizes de 33 cenários por cliente e 43 condições de tempo. O [source check](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/actions/runs/42714754373) aprovou 51 controles. O runner foi efêmero, sem serviço persistente, e seu registro foi removido.

A interação comum foi observada com servidor e dois clientes separados: seis habilidades; seleção sem disparo; wheel; drag; bloqueio por help; Charge hold/release; cancelamento por perda de foco; identidades distintas e reconexão; HUD e dano em 800×450, 1280×720 e 1920×1080. Os quatro encerramentos da sessão retomada tiveram código zero. Não são 1.770 casos de UI nem medição de latência de hardware/WAN.

Os dois Editors terminaram em Edit Mode, sem cena alterada, com zero erros/avisos novos na observação de repouso. O erro de inspeção do Pipeline foi conservado antes do reset e não foi atribuído ao jogo. Mensagens sobre shaders não suportados/removidos são informativas no URP instalado; efeitos não exercitados não recebem aprovação por associação. Um erro nativo de gravação do cache PSO de uma sessão anterior não se repetiu no shutdown normal posterior; sua causa continua não estabelecida.

**Pendências obrigatórias:** RAM suficiente para repetir a mesma carga de 30 clientes mantendo o piso de 768 MiB; investigação das dez perdas históricas; matriz de quatro perfis × três repetições × 600 s e soak mixed de 7.200 s; reprodução em outro PC físico quando disponível. O usuário informou que somente este PC está disponível. O clone ParrelSync não satisfaz esse requisito. Um ensaio curto de 16 clientes não comprova capacidade prolongada de 16 nem de 30.

Consulte o [registro atual](../../ReadinessImplementation.md) e o [plano aprovado](../../ProductionReadinessPlan.md). O [recibo inicial](../ReadinessAudit-2026-11-09/assessment.json) permanece intacto; as falhas e tentativas antigas descritas no registro não são reclassificadas pelo PASS final.
