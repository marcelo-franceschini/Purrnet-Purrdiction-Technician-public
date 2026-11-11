# Checkpoint de habilidades e aceite funcional

Data: 2026-11-11. **Prontidão geral: INCOMPLETE.** Este checkpoint publica a fonte atual, ferramentas e evidências selecionadas antes da retomada autônoma de Luna. Não declara aprovação de produção.

**Autorização posterior ao retrato das evidências:** Luna deve concluir o aceite funcional e, quando aprovado, pode executar a qualificação longa já planejada se recursos/ambiente permitirem. Os campos de etapas adiadas abaixo descrevem a coleta histórica, não uma proibição da próxima sessão. Preservar budgets/metas e piso de RAM de 768 MiB; não reduzir requisitos para declarar PASS. O modelo atual encerra seu trabalho após commit/push.

Fonte executada: base Git `847fb7aa9de92c23bd3cff465222384e617ea28f` mais alterações de habilidades, identificadas pelo digest `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`. Protocolo 12, conteúdo `ability-examples-26-v3`, 26 definições e seis opções de modificador. Unity 6000.6.8f1, Windows x64 Mono, laboratório local loopback. Os scripts externos de aceite têm hashes próprios nos recibos; não fazem parte desse digest de gameplay.

A fonte foi exportada independentemente do índice Git preparado para publicação; seu digest coincide byte a byte com o candidato executado. Os campos vazios de importer gerados pelo Unity foram preservados, com tratamento de whitespace específico de `.meta` no Git; nenhuma normalização de fonte foi usada para substituir a identidade validada.

## Resultados preservados

| Escopo | Resultado e limite |
| --- | --- |
| Gate integrado e77397fd | PASS, 2.258 checks/11 suites, quatro builds/manifests, inspeção release e smoke dedicado com dois clientes. |
| Mixed sem/com trace | PASS, 78/78 e 75/75 aceitações; comparação com overhead médio 1,681%, limite 5%. |
| Burst 80/20/2% | PASS, 525/525 aceitações, análise completa e coleta sem drops/faults. Dois clientes/120 s não qualificam capacidade. |
| Bind | Oito casos de interação PASS nos dois papéis; seis casos anteriores de prazo, reaplicação e morte/respawn também PASS por injeção identificada. |
| Blizzard positivo | Dois PASS para cursor válido móvel, velocidade e Release/limpeza. Cliente teve lacunas até HoldGrace; não é input contínuo. |
| ConeBreath | Owner 001 INCOMPLETE por gap. Owner 002 preserva FAIL original do analisador; reanálise corrigida INCOMPLETE porque houve contato/dano e o voo livre não ficou demonstrado. |
| Controles do analisador Cone | Nove controles offline PASS; não são teste novo de runtime. |
| Conferência local para publicação | Test-Repository PASS: 155 entradas/155 GUIDs; Test-VerificationTools PASS: 51 controles. Nenhum Unity foi iniciado para publicar. |

Continuam pendentes voo livre/contact damage de ConeBreath, negativos espaciais de Blizzard, Grenade preview/voo/impacto/cobertura, visuais das armas/troca durante carga e vida/limpeza/reconciliação. Capacidade, matrizes longas e soak permanecem adiados; outro PC e interação manual de release comum não recebem qualificação por associação. O [relatório completo](../../TestRun-AbilityCorrections-2026-11-10.md), [contexto atual](../../ProjectContext.md) e [handoff](../../Luna-AcceptanceHandoff-2026-11-10.md) diferenciam cada execução e as versões novas ainda NOT RUN.

## Arquivo e integridade

- [assessment.json](assessment.json) resume o estado deste checkpoint.
- [manifest.json](manifest.json) fixa tamanho e SHA-256 do ZIP e de suas 1.774 entradas. Todas foram reabertas e conferidas depois da compressão.
- [evidence.zip](evidence.zip), em Git LFS, contém 18.686.914 bytes; SHA-256 `30217f5e6c2c88fafb67b8869b1079bb848e1eab5554134be5fba2c3bc6e6902`.

O ZIP usa os prefixos `host/TestResults/`, `clone_2/TestResults/` e `build-manifests/`. Preserva recibos, XMLs, journals, CSVs/TSVs, capturas e scripts de ensaio selecionados, inclusive tentativas falhas/incompletas. O inventário é seleção de evidência, não backup integral do workspace. Exclui players/executáveis, caches/Library, logs brutos de Editor/runtime/licença, credenciais e backups de cenas não salvas. Os logs completos e SceneRecovery continuam locais. Arquivos de código dentro do ZIP são evidência histórica de ensaios; não devem ser importados para Assets.

Os links locais `../TestResults/...` dos relatos referem-se ao ambiente original e continuam ignorados no Git. Para examinar remotamente, localizar a entrada equivalente no ZIP pelo manifest; os prefixos distinguem host e clone. Extração deve usar diretório isolado e curto, com suporte a caminhos longos, sem sobrescrever os TestResults originais.

Para obter o objeto LFS em um checkout com download adiado:

```powershell
git lfs pull --include="Documentation/Evidence/AbilityAcceptance-2026-11-11/evidence.zip"
Get-FileHash Documentation/Evidence/AbilityAcceptance-2026-11-11/evidence.zip -Algorithm SHA256
```

As versões corrigidas do harness estão fora de Assets em [AbilityAcceptanceFixtures](../AbilityAcceptanceFixtures-2026-11-11/README.md). Sua publicação não converte recibos antigos em PASS, nem substitui a próxima execução de Luna.
