# Guia para Luna: executar, acompanhar e relatar os próximos testes

Data: 2026-11-10. **Roteiro atualizado após os probes básicos de Luna e o reforço dos checks.** Começar pelo [handoff atual](Luna-AcceptanceHandoff-2026-11-10.md), que detalha o aceite restante, o observador de Editor e o clone correto. “Listen” significa acompanhar processos, progresso, recibos e relatos do usuário até o relatório final.

**Atualização vigente após as cargas de 11/11:** o gate [e77397fd](../TestResults/Verification/e77397fd3bdf4b6d99c48a2aec659f8d.json), quatro builds, duas cargas mixed, comparação e burst já passaram no digest `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`. **A próxima tarefa é somente o aceite Play pendente descrito no início do handoff.** Não repetir as etapas 3–5 com fonte igual. Os estados, digests e planos anteriores abaixo documentam a preparação e ficam superados por esta atualização; os critérios de aceitação permanecem exigidos.

**Fixture Bind corrigida e executada:** [instruções e runner](Evidence/AbilityAcceptanceFixtures-2026-11-11/README.md); seis casos PASS para prazo, reaplicação e morte/respawn, com vítimas nos dois papéis e estado confirmado pelo cliente. Ainda faltam movimento/ações sob Bind e os outros critérios Play. Esses seis casos injetam o efeito explicitamente; não qualificam sua entrega por um ataque nem o aceite inteiro. Conferir os resultados novos no fim do relatório antes de repetir algum caso.

**Revisão de ordem posterior:** o gate integrado `40c782034fca4b989178a5369d95fa01` terminou PASS, saída 0, `completed` / `regression-build-smoke`. **Próxima execução: etapas 4–5**, com fonte/manifests conferidos; não repetir o gate com fonte igual. Builds/smoke podem rodar enquanto o aceite visual/específico está INCOMPLETE. As cargas exigem o gate integrado aprovado e a comparação aprovada antes do burst; o aceite Play continua exigido para concluir o ciclo, mas não é mais pré-condição documental da compilação/integração. As instruções antigas em sentido contrário abaixo ficam superadas por essa revisão. Nenhum orçamento, expectativa ou critério foi reduzido.

## Decisão e evidência

**Faltam critérios específicos de aceite; não repetir isoladamente o gate rápido com fonte igual.** O ChecksOnly atual [d6d3356a](../TestResults/Verification/d6d3356a1bb444baa2b172db9fb2dbdb.json) terminou em `completed` / `PASS`: 11 suites, **2.258 checks**, zero falhas. Grenade cliente já recebeu confirmações independentes. O [gate integrado](../TestResults/Verification/40c782034fca4b989178a5369d95fa01.json) também passou, incluindo quatro builds, inspeção release e smoke; o aceite específico permanece separado e INCOMPLETE.

- Commit de base: `847fb7aa9de92c23bd3cff465222384e617ea28f`; há alterações locais, portanto o commit sozinho não identifica o candidato.
- Digest do ChecksOnly e da execução integrada atual: `1737605c51b9131e77faee3cb5590f3cce11e5813c70c282630d9257d8024a50`.
- Contrato atual: protocolo **12**, conteúdo `ability-examples-26-v3`, **26 definições** e seis escolhas de modificador, incluindo None e Bind. IDs 40 e 41 aposentados.
- Os quatro manifests publicados em `Build/V0.2.0.7/{smoke,release}/{client,server}` estão `completed`, schema 2, fonte `1737605c51b9131e77faee3cb5590f3cce11e5813c70c282630d9257d8024a50` e RunId `40c782034fca4b989178a5369d95fa01`. São os players aprovados para as próximas cargas.

| Verificação restante | Motivo e benefício | Custo e alternativa | Evidência exigida |
| --- | --- | --- | --- |
| Play curto com host e clone, mais inspeção visual | Exercitar entrada, rede e apresentação das habilidades alteradas; checks de simulação não mostram a imagem nem a interação completa | Dois Editors no mesmo PC; pode parar antes dos builds para corrigir um defeito observado | Identidade dos dois endpoints, observação autoritativa, resultado por caso e capturas locais |
| Gate padrão com builds correspondentes — concluído | Quatro alvos, isolamento release e smoke real já passaram na fonte atual | Não repetir sem mudança de fonte ou motivo concreto | Recibo PASS `40c782034fca4b989178a5369d95fa01` e quatro manifests correspondentes |
| Par curto sem/com `InputTrace` | Validar se a observação conserva a coorte e respeita o orçamento antes de investigar perdas | Duas medições de 120 s mais preparação/encerramento; alternativa é adiar a investigação, sem alegar causa corrigida | Dois resultados, análise completa e comparação aprovada |
| Uma reprodução curta burst com impairment | Verificar se a perda reaparece na fonte corrigida e recolher o caminho de entrada | Dois clientes, 120 s de medição; não aumentar duração/população automaticamente | Coorte inteira, aceitações, perdas, p99, estado do coletor e encerramento |

Não acrescentar testes apenas para repetir o que os 2.258 checks já cobrem. Os controles incluem consultas de armas, motor, expectativa de carga e pulso sintético com callback atrasado; continuam necessários os critérios de rede/renderização. Uma falha nova pode justificar uma regressão específica.

## 1. Preparação da sessão

Ler [ProjectContext](ProjectContext.md), [correções](AbilityCorrections-2026-11-10.md), [relatório](TestRun-AbilityCorrections-2026-11-10.md) e [BuildAndValidation](BuildAndValidation.md). Trabalhar na raiz `C:\Users\PC\Documents\GamesFolder\Purrnet-Purrdiction-Technician`, Unity **6000.6.8f1**, sem atualizar SDK, pacotes ou Editor para executar este roteiro. Preservar alterações locais e evidências anteriores.

Usar a skill `unity-cli` para operar os Editors. Conferir a versão atual da CLI e seu help; a versão do Editor continua fixada pelo projeto. Descobrir as ferramentas disponíveis com `unity command --project-path <raiz> --format json`, direcionando original e clone explicitamente. Confirmar o caminho real da sessão antes de enviar comandos. O clone usado e verificado por Luna fica em `C:\Users\PC\Documents\GamesFolder\Purrnet-Purrdiction-Technician_clone_2`; reconferir junctions/Packages antes de abrir. `clone_0` é legado; não usar a pasta antiga `Game/GameFolder`.

Executar Unity na conta Windows normal `PC`, fora do sandbox quando necessário e com a permissão de execução correspondente. O status de licença da conta isolada não representa a sessão licenciada. Não reiniciar o Licensing Client com base nesse status. Não fechar um Editor com trabalho não salvo; salvar/preservar esse trabalho antes de fechá-lo.

Antes de lançar algo, identificar se já há um runner deste ensaio ativo e acompanhá-lo em vez de duplicar. Para conferir a fonte, em PowerShell com execução de scripts permitida apenas para o processo, usar:

```powershell
Set-Location 'C:\Users\PC\Documents\GamesFolder\Purrnet-Purrdiction-Technician'
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass -Force
. .\Scripts\CI\Verification.Common.ps1
Get-VerificationSourceDigest (Get-Location).Path
```

Se o digest mudou, o PASS anterior permanece histórico. Executar `Invoke-ControllerVerification.ps1 -ChecksOnly` antes de Play; falha interrompe a sequência. Se permanecer igual, avançar diretamente. Mudanças somente em Documentation não entram nesse digest.

## 2. Probes curtos e revisão visual

Conferir ausência de erros de compilação; original como host, clone como cliente, em loopback. Confirmar dois peões distintos, posse correta e mesmo protocolo/configuração. Não importar C# enquanto ambos estiverem em Play. Fixtures temporárias devem existir nos dois processos quando afetarem colisão e desaparecer ao sair de Play; não salvar a fixture na cena.

O harness existente oferece `NetworkCombatProbe.BeginDefinition(AbilityDefinitionId, float holdSeconds=-1)` e `NetworkCombatProbe.Result`; para UI, `NetworkTrainingUiProbe.Begin()` e `NetworkTrainingUiProbe.Result`. Chamá-los pelo eval descoberto no Editor, um de cada vez, com Game View focada. Esperar resultado terminal e confirmação autoritativa de equipamento antes do próximo caso. O probe genérico demonstra cast/dano; não substitui os critérios específicos abaixo. Nunca atribuir PASS visual apenas pelo texto do probe.

Executar os casos nos dois papéis, host e cliente independente, sem precisar testar as 156 combinações de definição/modificador nesta rodada:

| Caso | Critério de aceitação |
| --- | --- |
| Roda/UI | Percorrer as 26 opções nos dois sentidos, voltar ao início, confirmar seleção autoritativa; seis modificadores; IDs 40/41 ausentes; atalhos 1–6 e UI sem ataque involuntário |
| Armas | `Slash`, `ChargedSlash`, `Thrust`, `LungeThrust`, `WeaponSpin`: trajetória correspondente, alvo atingido uma vez por ativação e parede bloqueando; segurar/soltar carga e trocar seleção sem cast residual |
| `ConeBreath` | Três orbs por pulso, abertura 70°, intervalo 18 ticks, limite de 24 ticks ou 6 unidades por orb; alvo pode receber novo pulso, sem repetição do mesmo impacto; Release para emissões novas e preserva orbs já emitidos |
| Projéteis/`Grenade` | Término por tempo ou distância; preview e voo/explosão concordam em chão livre e com cobertura, sem dano através da parede |
| `SustainedBlizzard` | Segue cursor válido a até 3 unidades/s, respeita alcance/solo/cobertura; manter cursor parado não move duas vezes por tick; Release encerra a área |
| `Bind` | Prazo de 120 ticks; impede movimento voluntário, salto, dash e lunge, permite ataque/magia; gravidade e recuperação de colisão continuam; reaplicação estende prazo único e morte limpa o estado |
| Vida/transientes | Release, morte, troca de vida e reconciliação não deixam área/projétil órfão nem duplicam ativação/dano; intenção retida não pode ser enviada antes do tick original nem reaplicada por replay |
| UI geral | Rodar `NetworkTrainingUiProbe`; observar posse/HUD, seleção sem tiro e captura de entrada pela ajuda |

Usar contador/tick/recibo autoritativo para medidas; uma captura visual isolada não prova prazo, deduplicação ou rollback. Se não for possível produzir reconciliação observável ou qualquer outro caso, registrar **NOT RUN** com a condição faltante. Uma desconexão ou perda de foco pode invalidar um probe sem demonstrar defeito de gameplay; preservar o resultado e repetir somente depois de corrigir essa condição identificada.

Registrar Console por janela de observação, incluindo warnings de input starvation; não misturar buffer histórico com erros novos. Ao terminar, parar primeiro clone e depois host e fechar os Editors de forma normal antes do batch. Se houver falha funcional, registrar e parar esta sequência; não editar gameplay ou afrouxar expectativas para produzir PASS.

## 3. Construir e executar o gate padrão

**Já executado: PASS** no recibo integrado acima. Esta etapa descreve como reconstruir somente se uma mudança posterior de fonte ou outro motivo concreto exigir nova validação. Com os Editors do checkout fechados, executar na conta licenciada:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-ControllerVerification.ps1 -ProjectPath .
```

Sem `-ChecksOnly` e sem `-Full`: o runner compila, repete as regressões como parte do gate integrado, gera os quatro players, inspeciona release e executa movimento/admissão e combate baseline. A repetição integrada é necessária aqui; não lançar mais um gate rápido separado com a mesma fonte.

Acompanhar o novo RunId em `TestResults/Verification/<RunId>.json` e seu log de Editor. Aprovar somente com `status: PASS`, `phase: completed`, `scope: regression-build-smoke`, código de saída 0 e digest conservado. Confirmar manifests schema 2 dos quatro destinos, fonte/configuração correspondentes e mesmo build runId. Não reaproveitar staging ou players antigos nem remover a validação de manifests. Uma alteração posterior de fonte exige novos endpoints.

Esse resultado ainda não valida interação manual no release comum, capacidade ou outro PC físico. Não chamar `-Full`, matriz de modificadores, matriz temporal nem qualificação de capacidade nesta sequência.

## 4. Observação pareada em dois clientes

Somente após aprovação do gate integrado e dos manifests correspondentes. O aceite visual pendente é registrado separadamente. Executar **sequencialmente**, com a mesma fonte/build, parâmetros e condições. Diretórios novos e exclusivos dentro de TestResults; não apagar uma tentativa existente. Exemplo para uma sessão PowerShell:

```powershell
$lunaProbeId = [guid]::NewGuid().ToString('N')
$lunaProbeRoot = Join-Path (Get-Location).Path ('TestResults\LunaAbilityFollowup-' + $lunaProbeId)
New-Item -ItemType Directory -Path $lunaProbeRoot | Out-Null
$lunaOff = Join-Path $lunaProbeRoot 'observer-off'
$lunaOn = Join-Path $lunaProbeRoot 'observer-on'

& .\Scripts\CI\Invoke-CombatLoad.ps1 -ProjectPath . -Clients 2 -Seconds 120 -RampSeconds 10 -SampleSeconds 2 -ClientFps 15 -Mode mixed -Profile Qualification -ReportDirectory $lunaOff
# Só executar a próxima linha se a anterior terminou aprovada.
& .\Scripts\CI\Invoke-CombatLoad.ps1 -ProjectPath . -Clients 2 -Seconds 120 -RampSeconds 10 -SampleSeconds 2 -ClientFps 15 -Mode mixed -Profile Qualification -InputTrace -ReportDirectory $lunaOn
# Só comparar depois dos dois resultados finais aprovados.
& .\Scripts\CI\Compare-InputObservation.ps1 -ControlRoot $lunaOff -ObservedRoot $lunaOn
```

Executar uma chamada por vez e inspecionar seu resultado antes da próxima; não colar todo o bloco como continuação incondicional. Preservar `$lunaProbeRoot`, `$lunaOff` e `$lunaOn` se trocar de processo PowerShell. O runner usa `Profile Qualification` para exigir entrega integral; isso não transforma dois clientes em qualificação de capacidade do produto, mesmo que o resultado local tenha `qualification: true`.

Exigir os dois `result.json` aprovados, `input-pipeline-analysis.json` completo, nenhum drop/fault/erro nativo do coletor, coorte aceita integral e `observer-comparison.json` com PASS. A comparação aplica orçamento fixo de overhead médio de 5%. CSV do observador só é finalizado no encerramento controlado; ausência durante a medição não prova falha. Encerramento forçado invalida a tentativa. Não usar `-TraceOff` como substituto de ausência de `-InputTrace`: são controles diferentes em runners diferentes.

## 5. Uma reprodução curta de perdas

Somente com a comparação aprovada, executar uma tentativa burst com impairment, mantendo dois clientes e 120 s de medição:

```powershell
$lunaBurst = Join-Path $lunaProbeRoot 'burst-impaired'
& .\Scripts\CI\Invoke-CombatLoad.ps1 -ProjectPath . -Clients 2 -Seconds 120 -RampSeconds 10 -SampleSeconds 2 -ClientFps 15 -Mode burst -Latency 80 -Jitter 20 -Loss 2 -Profile Qualification -InputTrace -ReportDirectory $lunaBurst
```

Se falhar, preservar a falha, coorte inteira e estágio observado. Conferir `result.json`, `metrics.json`, `action-reliability.json`, `events.json`, `server.performance.json`, diários e `input-pipeline-analysis.json` que efetivamente existirem. Não descartar ações sem aceitação nem tratar sua ausência como coleta bem-sucedida. Diferenciar perda anterior ao sanitizador, rejeição explícita, expiração e falta de evidência; não inferir uma causa além do que os diários mostram.

Se passar, relatar “perda não reproduzida em dois clientes/120 s neste perfil”; isso não resolve as dez perdas históricas nem o caso impaired de 30 clientes. Não aumentar automaticamente população, duração ou número de tentativas. Memória livre abaixo de **768 MiB**, overflow, erro de runtime ou coletor incompleto interrompem o avanço; preservar os gates e processos alheios.

## 6. Acompanhar (listen) e apresentar o resultado

- Antes de cada lançamento, registrar comando, início UTC, caminho da fonte, digest, build/runId, PID e caminhos de stdout/stderr/recibo em uma pasta exclusiva da sessão. Helpers em background devem usar `Start-Process -WindowStyle Hidden`, com saídas redirecionadas. Não abrir janela visível salvo necessidade de interação nos Editors.
- Usar sessões de execução que devolvem controle enquanto o comando continua. Consultar a mesma sessão/PID e as caudas dos arquivos a cada 15–30 s; manter atualizações ao usuário em até 60 s. Não confundir o timeout da chamada de ferramenta com o encerramento do processo e não lançar outro runner porque o log ficou quieto.
- Um recibo `INCOMPLETE` pode indicar execução ativa ou encerramento incompleto: conferir processo, fase, timestamps e erro. Processo encerrado sem recibo final completo não é PASS. RunId histórico e PID reutilizado não identificam uma execução nova.
- Ao receber relato ou correção do usuário durante o ensaio, registrar o caso, papel, habilidade/modificador e comportamento esperado/observado. Incorporar a informação sem reiniciar toda a sequência.
- Parar somente peers/runner identificados como pertencentes à tentativa, preferindo `.quit` e os mecanismos de cleanup mantidos. Guardar artefatos de FAIL e INCOMPLETE. Não copiar logs de licença nem conversas brutas para a documentação compartilhada.

Atualizar [TestRun-AbilityCorrections-2026-11-10.md](TestRun-AbilityCorrections-2026-11-10.md) em uma seção nova; preservar as tentativas anteriores. Para cada etapa, registrar **PASS / FAIL / INCOMPLETE / NOT RUN**, horários, comando, identidade da fonte/configuração, resultado concreto e links. Incluir tentadas/aceitas/ausentes/rejeitadas, duplicações, p99, RAM mínima, drops/faults do trace, warnings e condição de encerramento quando disponíveis. Campo ausente deve ficar “não coletado”, nunca zero inventado.

Ao finalizar, explicar ao usuário o que passou, o que falhou, o que não executou e se há evidência suficiente para o próximo passo. **Matriz completa, progressão 2/8/16/30, repetições de 600 s e soak de 7.200 s continuam adiados até pedido explícito.** Segundo PC físico e interação no release comum continuam pendentes separados; clone não é outro PC.

## Mensagem pronta para a próxima Luna

> Leia Documentation/Luna-AcceptanceHandoff-2026-11-10.md e siga a prioridade atual. Confira o digest aprovado de 2.256 checks; reutilize os Editors abertos se ainda existirem. Confirme Grenade cliente com o runner e examine seu input trace; complete os critérios restantes com evidência visual/autoritativa, sem reiniciar a checklist inteira. Depois execute o gate integrado e as três medições curtas, sequencialmente. Acompanhe até os recibos finais e atualize o relatório. Preserve alterações locais e falhas. Não altere gameplay/gates para fazer passar. Não inicie capacidade, matriz longa ou soak.
