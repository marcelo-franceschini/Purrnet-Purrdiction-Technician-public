# Visão do jogo e requisitos recuperados

Estado em 2026-11-09: síntese de intenção recuperada das conversas originais. Este documento não amplia a qualificação técnica nem constitui um plano de implementação aprovado para todos os sistemas futuros.

## Jogo pretendido

O objetivo é um RPG de ação online PvPvE, com exploração, coleta de recursos e combate entre jogadores e contra o ambiente. A estrutura deve transmitir a sensação de um MMO sandbox por meio de mapas instanciados e cidades seguras.

O jogador prepara a expedição na cidade, interage com um portal ou NPC para entrar no matchmaking de um mapa, explora e combate, depois extrai e retorna ao hub. Cada mapa deve impor um limite rígido de poder permitido. Albion e o lobby de ARC Raiders foram usados como referências para explicar essa intenção, sem definir uma cópia integral das suas regras. Fonte: [M01, mensagem do usuário na linha 5057](Investigation/Sources.md).

O usuário também relacionou esse objetivo a mapas gerados. Algoritmo, persistência, sementes e regras de geração não foram definidos no trecho recuperado. Fonte: [M04, linha 57](Investigation/Sources.md).

## Metas e hipóteses

| Tema | Intenção recuperada | Situação |
| --- | --- | --- |
| Hubs | Cidades totalmente seguras entre expedições | Direção de produto; implementação não estabelecida neste laboratório |
| Entrada no mapa | Matchmaking acionado por portal ou NPC | Direção de produto; serviço não estabelecido |
| Poder | Limite rígido por mapa | Regra pretendida; cálculo e aplicação ainda precisam de especificação |
| População | Algo como 20–50 jogadores por mapa | Hipótese inicial do usuário; não é capacidade comprovada |
| Escala | Distribuir demanda entre instâncias | Intenção de arquitetura; topologia e operação ainda precisam de decisão |
| Custos | Investigar alternativas à solução anterior Fusion + Edgegap | Motivação para o protótipo; nenhuma economia garantida |
| Backend | Nakama, PostgreSQL e Agones foram mencionados numa sugestão de terceiro | O usuário depois pediu uma base Nakama/PostgreSQL no protótipo de outubro; Agones permaneceu uma alternativa. Isso não estabelece adoção no laboratório atual |

M01 descreve um protótipo anterior. Seus testes e ações de infraestrutura não validam automaticamente este repositório. A leitura ampliada encontrou o pedido direto de uma base Nakama/PostgreSQL na linha 5233. As respostas nas linhas 5371, 5721 e 6488 relatam preparação, execução local e autenticação experimental naquele projeto; são relatos históricos do assistente, não verificações desta investigação.

O diretório daquele protótipo, indicado pelas fontes como Documents/multiplayer-game, não estava disponível na consulta local deste encerramento. Nenhuma integração Nakama/PostgreSQL/Agones foi encontrada nas fontes de jogo, scripts e manifestos pesquisados da base atual. Reaproveitar essa experiência requer uma decisão técnica para o contexto presente.

Esta informação corrige a síntese inicial, na qual ainda não havia sido localizado o pedido posterior à sugestão do terceiro.

## Decisões recuperadas e aplicação atual

Os localizadores M01–M05 estão em [Sources.md](Investigation/Sources.md). Uma escolha de um protótipo não se torna automaticamente regra do outro.

| Decisão ou pedido | Origem | Aplicação atual |
| --- | --- | --- |
| Investigar Unity/PurrNet como base de um ARPG PvPvE autoritativo | M01/41 e M02/13,148,474 | Direção preservada; os limites de segurança do laboratório continuam explícitos |
| Hubs seguros, expedições, extração e poder limitado por mapa | M01/5057 | Visão do produto; serviços e regras completas ainda não implementados aqui |
| Experimentar uma base Nakama/PostgreSQL | M01/5233 | Pedido explícito para o outro protótipo. Não importar serviços ou suas credenciais neste levantamento |
| Usar Docker por CLI e obter um guia administrativo | M01/5448,6495 | Preferências históricas de operação e clareza; não exigem instalar ou iniciar Docker nesta base |
| Avaliar Agones/k3s | M01/5030,5057 | Pergunta e alternativa discutida; nenhuma implantação/adoção confirmada nesta investigação |
| Manter controle do servidor desde o controlador | M02/148,474 | Requisito vigente. A previsão do cliente não é autoridade |
| WASD, Shift +30%, Ctrl com cooldown de 2 s e Space | M02/13 | Contrato atual. Dash a 2,00 da caminhada e duração de 0,15 s são interpretações implementadas |
| Rampas em vez de lógica específica de escadas | M02/13 | Mantido; não introduzir um resolvedor ao reorganizar o código |
| Câmera diagonal e movimento alinhado à câmera | M02/973,1178 | Feedback incorporado; câmera não passa a ser fonte da simulação do servidor |
| Priorizar combate bruto, sem precisar de animações nesta etapa | M02/3609 | Prioridade do laboratório; não elimina a possibilidade de animações no produto futuro |
| UI de seis habilidades e spawn compartilhado para os clientes | M02/7418,7529 | Mantido. A implementação conserva colliders do mundo e hurtboxes; desabilita bloqueio físico entre jogadores |
| Escudo 30, espera de 5 s e regeneração de 6/s; retirar do RMB | M02/9088 | Mantido. Detalhes de recarga após dano parcial são decisões complementares do contrato atual |
| Modificadores com durações solicitadas e números de dano em vermelho escuro | M02/9151,9601 | Mantido. Dano por tick do DoT e regras complementares de silêncio/refresh não foram especificados integralmente no pedido |
| Verificar autoridade e carga com 30 jogadores | M02/10955 | Testes históricos e limites preservados; pedido de verificação não é evidência de aprovação total |
| Adiar AWS naquele momento e estudar primeiro combate | M02/3463,3482 | Distinguir da infraestrutura do protótipo de outubro. Nenhum comando de nuvem antigo é autorização atual |
| Documentar plano, mudanças e funcionamento para o usuário | M02/1834,1995,3349 | Manter documentação ligada à versão e às evidências |
| Repositório colaborativo, documentação versionada e portabilidade | M03/17–309 | A raiz Git/Unity é a fonte de desenvolvimento; o legado fica como referência |
| Estudar escrita/manutenção antes de propor refatoração | M05 | Critérios e diagnóstico em CodeWritingStudy; nenhuma mudança de gameplay nesta investigação |

## Papel do laboratório atual

O laboratório em Unity com PurrNet e PurrDiction fornece a base de movimento, previsão, autoridade e combate. O escopo técnico vigente é o da [visão geral](../README.md), da [arquitetura](Architecture.md) e dos [limites de segurança](Security.md).

Requisitos diretos recuperados em M02:

- WASD, corrida com Shift a 30% acima da caminhada, dash com Ctrl e intervalo de 2 s, salto com Space e interação com rampas.
- Nenhum resolvedor específico de escadas; escadas visuais usam rampas de colisão.
- Cada jogador admitido recebe seu controlador. A direção de movimento acompanha a câmera após a correção pedida pelo usuário.
- Servidor decide resultados válidos; previsão do cliente serve à resposta dos comandos e permanece não confiável.
- Priorizar o funcionamento bruto do combate e a representação de seus volumes antes de animações.
- UI para selecionar seis habilidades e usar a selecionada com LMB; acesso de todos os clientes e spawn compartilhado.
- Escudo comum de 30, início de regeneração após 5 s sem dano e recuperação de 6 por segundo; retirada da habilidade do RMB.
- Números de dano do dummy em vermelho escuro.
- Modificadores aplicáveis a cada habilidade: nenhum, lentidão de 50% por 3 s, atordoamento de 1 s, silêncio de 2 s e dano ao longo de 3 s.
- Verificar duplicação, cancelamentos, combinações e limites de autoridade, com métricas de latência e confiabilidade.

Os localizadores de cada pedido estão em [M02](Investigation/Sources.md). Valores complementares escolhidos durante a implementação não viram requisitos diretos por associação. Por exemplo: a interpretação atual de dash como duas vezes a caminhada e sua duração de 0,15 s estão no [manual](UserManual.md); o pedido inicial não especificou essa duração.

## Limites que devem acompanhar a visão

O relatório histórico V0.2.0.7 registra 7.866 requisições aceitas de 7.876 no teste curto de 30 clientes. Dez não chegaram ao sanitizador, sem estágio exato de perda identificado. Isso não qualifica a faixa de 20–50 jogadores nem estabelece prontidão de produção. Consulte [a validação e suas condições](Input-Fix-ValidationV0.2.0.7.md).

Ainda precisam de definição: regras de perda de itens na extração/morte, economia e persistência, composição dos grupos, cálculo do poder, objetivos de latência por região, orçamento operacional e critérios de capacidade. Essas perguntas não impedem a recuperação das ferramentas e evidências antigas.

## Processo esperado

O usuário pediu documentação versionada, clareza para explicar o funcionamento, planejamento antes de mudanças relevantes, colaboração com outros programadores e preparação para outro PC. Fontes: M02 e M03. O protocolo atual acrescenta rastreabilidade e critérios de conclusão em [Investigation/Protocol.md](Investigation/Protocol.md).
