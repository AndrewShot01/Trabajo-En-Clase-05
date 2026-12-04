# Facilita reutilizar el cliente HTTP del script con nombre legible para comandos.
import importlib.util
from pathlib import Path
spec = importlib.util.spec_from_file_location('pruebas_estadisticas',Path(__file__).with_name('probar-estadisticas.py'))
modulo = importlib.util.module_from_spec(spec)
spec.loader.exec_module(modulo)
http = modulo.http
