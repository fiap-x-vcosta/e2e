# language: pt
Funcionalidade: Processamento no compose e2e
  Como sistema FIAP X
  Quero processar frames após a triagem e cancelar em andamento
  Para validar o handoff upload → processamento no compose

  Cenário: Handoff até sucesso com progresso e zip
    Dado que o compose e2e está saudável
    Quando registro um usuário com senha "senha-teste"
    Então recebo um JWT com subject do usuário
    Quando envio um vídeo de amostra para upload
    Então o upload é aceito com um videoId
    Quando o processamento conclui o vídeo
    Então a listagem mostra status "Sucesso"
    E o progresso SystemApi do vídeo está em 100
    E consigo obter a URL assinada do zip

  Cenário: Cancelamento durante o processamento
    Dado que o compose e2e está saudável
    Quando registro um usuário com senha "senha-teste"
    Então recebo um JWT com subject do usuário
    Quando envio um vídeo longo de amostra para cancelamento
    Então o upload é aceito com um videoId
    Quando a triagem conclui o vídeo
    Quando o handoff do processamento está disponível
    Quando o processamento está em andamento
    Quando solicito cancelamento do vídeo
    Então o cancelamento é aceito
    Quando o cancelamento é confirmado
    Então a listagem mostra status "Cancelado"

  Cenário: Dois vídeos em paralelo chegam a sucesso
    Dado que o compose e2e está saudável
    Quando registro um usuário com senha "senha-teste"
    Então recebo um JWT com subject do usuário
    Quando envio dois vídeos de amostra para upload
    Quando o processamento conclui os dois vídeos
    Então ambos os vídeos estão com status "Sucesso"
