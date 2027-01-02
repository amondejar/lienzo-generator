# Publicar una versión

`release.yml` publica en nuget.org al subir una etiqueta `vX.Y.Z`. Antes compila, pasa las pruebas, instala el paquete y lo usa. Si algo falla, no se publica nada.

## Una sola vez

1. **nuget.org**, con tu usuario: *Trusted Publishing → Create policy*. Propietario `amondejar`, repositorio `lienzo-generator`, archivo `release.yml`.
2. **GitHub**, en este repositorio: *Settings → Secrets and variables → Actions → New repository secret*. Nombre `NUGET_USER`, valor tu nombre de usuario de nuget.org. No es una clave.

## Cada versión

1. Cambia `<Version>` en `Directory.Build.props` y súbelo a `main`.
2. Espera a que `ci` termine bien.
3. Sube la etiqueta:

```
git tag v0.3.0
git push origin v0.3.0
```

Una versión publicada en nuget.org no se puede borrar ni volver a subir, solo ocultar. Tarda unos minutos en aparecer.
