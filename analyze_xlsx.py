import zipfile
import os
import re

refs = r'C:\Users\010754-eduardo\Documents\Eduardo\Inteligencia Artificial\_PROJETOS\horas_extras\referencias'
arquivos = sorted([f for f in os.listdir(refs) if f.endswith('.xlsx')])

print('=== ANÁLISE DAS ABAS DOS 8 ARQUIVOS XLSX ===\n')

for i, arquivo in enumerate(arquivos, 1):
    path = os.path.join(refs, arquivo)
    print(f'{i}. {arquivo[:65]}')

    try:
        with zipfile.ZipFile(path, 'r') as z:
            # Ler workbook.xml
            wb = z.read('xl/workbook.xml').decode('utf-8')

            # Extrair nomes das abas
            abas = re.findall(r'name="([^"]+)"', wb)

            if abas:
                print(f'   Abas: {", ".join(abas)}')
            else:
                print(f'   Sem abas encontradas')

            # Contar worksheets
            sheets = [f for f in z.namelist() if 'worksheets/sheet' in f]
            print(f'   Worksheets: {len(sheets)} arquivo(s)')

    except Exception as e:
        print(f'   Erro: {str(e)[:60]}')

    print()

# Resumo
print('\n=== RESUMO ===')
print(f'Total de arquivos: {len(arquivos)}')
print('\nFormatos encontrados:')
print('- EXTRAS_COM_GESTORES.xlsx (tipo 1: Importação competência)')
print('- REL HORAS EXTRAS - GESTOR MM-2026.xlsx (tipo 2: Folha mensal) - 6 arquivos (03-08)')
print('- RELATÓRIO DIVERGÊNCIAS... (tipo 3: Formato alternativo) - 1 arquivo')
