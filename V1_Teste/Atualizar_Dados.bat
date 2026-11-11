@echo off
REM Atualizar Dados — Processa arquivo XLSX e carrega no Dashboard
REM Clique duplo para converter seu arquivo de ponto em dados do painel

setlocal enabledelayedexpansion

REM Detectar caminho do script
set "SCRIPT_DIR=%~dp0"
set "PASTA_BRUTOS=%SCRIPT_DIR%01_arquivos_brutos"
set "PASTA_PROC=%SCRIPT_DIR%02_processados"

echo.
echo ========================================
echo   Atualizador de Dados — Horas Extras
echo ========================================
echo.

REM Validar se pasta de arquivos brutos existe
if not exist "%PASTA_BRUTOS%" (
    echo ❌ ERRO: Pasta 01_arquivos_brutos nao encontrada!
    echo.
    echo Crie a pasta: %PASTA_BRUTOS%
    pause
    exit /b 1
)

REM Procurar arquivo XLSX na pasta brutos
echo 🔍 Procurando arquivo XLSX em: 01_arquivos_brutos/
set "ARQUIVO_XLSX="

for %%F in ("%PASTA_BRUTOS%\*.xlsx") do (
    if not "%%F"=="" (
        set "ARQUIVO_XLSX=%%F"
        goto encontrado
    )
)

echo ❌ Nenhum arquivo XLSX encontrado em 01_arquivos_brutos/
echo.
echo Por favor:
echo   1. Baixe o relatorio de ponto da sua empresa
echo   2. Coloque em: 01_arquivos_brutos/
echo   3. Volte aqui e clique em: Atualizar_Dados.bat
echo.
pause
exit /b 1

:encontrado
echo ✅ Arquivo encontrado: %ARQUIVO_XLSX%
echo.

REM Validar se pasta de processados existe (criar se nao)
if not exist "%PASTA_PROC%" (
    echo 📁 Criando pasta 02_processados...
    mkdir "%PASTA_PROC%"
)

REM Por enquanto, copiar dados fake (depois sera motor PowerShell)
echo ⚙️ Processando arquivo...
echo.

REM PLACEHOLDER: Aqui entra motor_conversao.ps1 (Sprint 3)
REM Por enquanto, mostrar instrucoes

echo ✅ Pronto para processar: %ARQUIVO_XLSX%
echo.
echo 📌 NOTA: Processamento automatico saira em Sprint 3 (V1.3)
echo.
echo 📘 Manual (por enquanto):
echo   1. Copie o conteudo do arquivo XLSX
echo   2. Cole em um editor de texto
echo   3. Envie para: support@seudominio.com
echo   4. Nos processamos e retornamos os dados
echo.
echo 💡 Alternativa: Use a Calculadora Gratuita
echo   Acesse: https://calculadora-ec141.vercel.app
echo.
pause
exit /b 0
