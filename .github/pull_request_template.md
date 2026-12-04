## O que muda e por quê
<!-- Uma ou duas frases. Título do PR em Conventional Commits, em inglês. -->

## Como foi verificado
<!-- Comando e resultado (valores visíveis). Ex.: `python3 -B Scripts/capsule.py verify --checks-only` -> PASS. -->

## Checklist
- [ ] Título em Conventional Commits (`feat`, `fix`, `refactor`, `docs`, `ci`, `build`, `test`, `chore`...)
- [ ] CI verde (`Format and Lint`, `Static Analysis and Verifier Tests`, `Unity Self-Hosted (Linux)`)
- [ ] `ControllerLab.unity` e os valores serializados dos validadores não mudaram (ou há justificativa)
- [ ] Arquivo novo em `Assets/` tem `.meta` com GUID único
- [ ] Nenhum segredo, token ou caminho pessoal
- [ ] Documentação afetada atualizada, ou registrada em `Documentation/Backlog.md`
