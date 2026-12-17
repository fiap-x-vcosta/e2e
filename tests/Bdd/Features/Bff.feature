# language: pt
Funcionalidade: BFF no compose e2e
  Como sistema FIAP X
  Quero atravessar a borda pública /bff
  Para validar proxy, listagem com progresso e download no compose

  Cenário: Auth, upload, progresso e download via BFF
    Dado que o compose e2e está saudável
    Quando registro um usuário via BFF com senha "senha-teste"
    Então recebo um JWT com subject do usuário
    Quando faço login via BFF com o mesmo e-mail e senha "senha-teste"
    Então recebo um JWT com o mesmo subject
    Quando envio um vídeo de amostra via BFF
    Então o upload é aceito com um videoId
    Quando o processamento conclui o vídeo via BFF
    Então a listagem BFF mostra status "Sucesso"
    E o progresso BFF do vídeo está em 100
    E consigo obter a URL assinada do zip via BFF

  Cenário: Cancelamento via BFF
    Dado que o compose e2e está saudável
    Quando registro um usuário via BFF com senha "senha-teste"
    Então recebo um JWT com subject do usuário
    Quando envio um vídeo longo de amostra via BFF para cancelamento
    Então o upload é aceito com um videoId
    Quando a triagem conclui o vídeo via BFF
    Quando o progresso BFF do vídeo fica disponível
    Quando o processamento está em andamento
    Quando solicito cancelamento do vídeo via BFF
    Então o cancelamento via BFF é aceito
    Quando o cancelamento é confirmado via BFF
    Então a listagem BFF mostra status "Cancelado"
