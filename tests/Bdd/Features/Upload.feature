# language: pt
Funcionalidade: Upload no compose e2e
  Como sistema FIAP X
  Quero aceitar mídia, triar thumbs e cancelar
  Para validar o contrato do upload-service no compose

  Cenário: Health, upload, triagem, thumb e cancelamento
    Dado que o compose e2e está saudável
    Quando registro um usuário com senha "senha-teste"
    Então recebo um JWT com subject do usuário
    Quando envio um vídeo de amostra para upload
    Então o upload é aceito com um videoId
    Quando a triagem conclui o vídeo
    Então a listagem mostra status "Enfileirado" com 5 thumbs
    E consigo baixar a thumb 0 como JPEG
    Quando solicito cancelamento do vídeo
    Então o cancelamento é aceito
