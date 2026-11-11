# Continuação dos testes para Luna — 2026-11-10

## Situação atual: execução concluída

A execução mais recente `a300ec0af6f24edf8141e1866c07a208` terminou em `completed` / `PASS`, com 2.256 checks nas 11 suites. O [handoff atualizado](Luna-AcceptanceHandoff-2026-11-10.md) identifica o digest, o pulso corrigido, o input trace e as confirmações de Grenade. Os Editors atuais ficaram abertos em Edit Mode para Luna; verificar os caminhos novamente antes de reutilizar. Não há teste ativo. Os PIDs e as instruções abaixo descrevem lançamentos históricos.

**Próxima sessão:** seguir o [handoff de aceite para Luna](Luna-AcceptanceHandoff-2026-11-10.md), que remete aos comandos de build/carga do guia anterior. Os probes básicos passaram, mas faltam critérios específicos visuais/de rede, builds correspondentes e observação curta de entrada. Os players publicados ainda têm digest anterior. Matriz longa e soak continuam adiados.

## Registro histórico do lançamento e acompanhamento

Pedido: corrigir a inicialização com Sol e deixar a espera/acompanhamento para Luna. A terceira execução abaixo já foi iniciada. Não iniciar outra cópia enquanto esta estiver ativa. Não editar código do jogo para esta etapa de acompanhamento e relatório.

O bloqueio anterior veio da conta Windows do sandbox (`CodexSandboxOffline`), que não conseguia acessar o serviço de licença da sessão normal (`PC`). Executar fora do sandbox confirmou a licença ativa e permitiu ao Editor conectar ao serviço e chegar à compilação. Não foi necessário encerrar nenhum processo de licença. Para novas operações de Unity, usar execução fora do sandbox com a autorização correspondente; não tentar reparar a licença com base no status visto pela conta isolada.

A primeira execução fora do sandbox (`046adbabbc5b4f7ba460aa739aae30fe`) compilou, aprovou 103 checks de motor e 100/101 de combate. A falha era uma premissa antiga de `CombatChecks`: o caso de capacidade reaproveitava uma fila com um comando agora retido corretamente após rollback. Sol corrigiu o teste de Editor: verifica retenção/entrega no tick original e limpa a fila antes de testar o limite de quatro comandos.

A segunda execução (`6120fae9b34b4b6ababc3174c16ab0ba`) aprovou motor (103), combate (101), treinamento (41), escudo (31) e modificadores (328). Parou em `AuthorityChecks`, que ainda classificava o valor 5 como modificador inválido; esse valor agora representa Bind. Sol corrigiu a faixa inválida para 6–255. Nenhuma fonte de gameplay foi alterada nesta etapa. As duas primeiras execuções terminaram em FAIL; não confundir com a terceira execução ativa.

## Execução iniciada

- Escopo: `Invoke-ControllerVerification.ps1 -ChecksOnly`; sem builds, matriz longa ou soak.
- Início UTC: `2026-11-10T18:55:45Z`.
- Processo PowerShell inicial: PID `16608`; executar a consulta de processo fora do sandbox para ter visibilidade correta.
- RunId: `f007d77aa5b7464db8e4782f000507cf`.
- Digest inicial: `5b07014a8b1ae473b0303d80beb6e4904759f0951145940700dd3194e56e28e2`.
- Recibo: [JSON da execução](../TestResults/Verification/f007d77aa5b7464db8e4782f000507cf.json).
- Saída do runner: [stdout](../TestResults/Verification/LunaHandoff-20261110-155204/current-stdout.log), [stderr](../TestResults/Verification/LunaHandoff-20261110-155204/current-stderr.log).
- Metadados do lançamento: [current-launch.json](../TestResults/Verification/LunaHandoff-20261110-155204/current-launch.json).

O log de Editor fica em `TestResults/Verification/f007d77aa5b7464db8e4782f000507cf.editor.log`. Consultar localmente; não copiar logs de licença para documentação compartilhada.

## Acompanhamento

Na raiz do projeto, ler o recibo e o fim da saída:

```powershell
Get-Content TestResults/Verification/f007d77aa5b7464db8e4782f000507cf.json -Raw
Get-Content TestResults/Verification/LunaHandoff-20261110-155204/current-stdout.log -Tail 20
Get-Content TestResults/Verification/LunaHandoff-20261110-155204/current-stderr.log -Tail 20
```

Enquanto o recibo indicar `INCOMPLETE`, aguardar e observar o progresso. O recibo inicial tem apenas identidade da fonte; o recibo final inclui fase, resultado e os 11 suites. Confirmar resultados frescos de todos os suites, digest e eventual falha antes de declarar sucesso. Ausência de saída por si só não demonstra processo encerrado.

O runner já aprovou os 51 controles de ferramentas. A compilação e o resultado funcional ainda dependem do recibo final. Se falhar, registrar a fase e o erro concreto; não repetir indefinidamente nem alterar os gates. Atualizar o [relatório dos testes](TestRun-AbilityCorrections-2026-11-10.md) com o resultado efetivo.

Para a etapa seguinte, consultar as [correções de habilidades e probes curtos](AbilityCorrections-2026-11-10.md). Não iniciar automaticamente matriz longa ou soak. O usuário quer trocar manualmente de modelo antes de esperas longas.
