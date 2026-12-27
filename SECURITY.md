# Segurança

## Versões atendidas

Só a versão mais nova recebe correções. O LemesTech se atualiza sozinho; se o seu estiver parado, baixe o
[LemesTech.exe mais recente](https://github.com/luucasleemes/lemestech/releases/latest).

## Como avisar sobre uma falha

**Não abra uma issue pública** para falhas de segurança. Use o
[aviso privado de vulnerabilidade](https://github.com/luucasleemes/lemestech/security/advisories/new) do GitHub,
com os passos para reproduzir e a versão afetada. A resposta vem assim que possível, e a correção sai numa versão nova.

## Como conferir o download

Cada Release traz o `LemesTech.exe.sha256`. No PowerShell:

```powershell
Get-FileHash .\LemesTech.exe -Algorithm SHA256
```

O resultado tem que ser igual ao do arquivo `.sha256`. O próprio atualizador do app faz essa conferência antes de trocar o `.exe`.
