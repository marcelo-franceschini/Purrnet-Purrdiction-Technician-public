# Preservação das fontes históricas de AgentTools

Data: 2026-11-09. Base de contexto Git: `d2b09e5f320c025f10112cb56b2b9e7eba670147`.

[source.zip](source.zip) preserva os 173 arquivos de AgentTools identificados no [inventário do legado](../../Investigation/Inventory/legacy-files.csv). Cada arquivo foi comparado ao hash do inventário antes da inclusão. Após fechar o ZIP, todos os 173 conteúdos foram lidos novamente e conferidos por tamanho e SHA-256.

- Fonte original: `Game/GameFolder/AgentTools`, preservada sem alteração.
- Conteúdo: 173 fontes e um `manifest.json`, total de 174 entradas.
- Soma dos arquivos de fonte: 571.489 bytes.
- Tamanho do ZIP: 257.969 bytes.
- SHA-256: `af8b7ea4d9df7758d8af2f790b36054b62adb46262fde8f96adac813bfeda3ca`.
- [Recibo estruturado](identity.json).

O manifesto registra caminho relativo, tamanho e hash de cada fonte. Foram usados timestamps constantes nas entradas para não depender do relógio/mtime da máquina. Os arquivos continuam com seus bytes originais.

Este é um arquivo histórico opcional para Git LFS. A regra já existente de `Documentation/Evidence/**/*.zip` se aplica a ele. Sua preparação não implica commit ou publicação remota.

Os arquivos incluem trechos de avaliação do Editor, instrumentação, instaladores de patches, publicação UVCS e automação de desktop. Eles não são dependências para abrir, compilar ou jogar. Consulte o [catálogo e as decisões](../../Investigation/LegacyToolsReview.md) antes de aproveitar uma ferramenta. Nomes e comandos históricos não constituem autorização para executá-la.

O arquivo não contém bancos de memória, conversas, builds executáveis ou logs brutos. Fontes de terceiros mantêm suas referências e os [avisos existentes](../../../THIRD_PARTY_NOTICES.md).
