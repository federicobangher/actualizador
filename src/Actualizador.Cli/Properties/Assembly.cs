// Actualizador sólo funciona en Windows (registro, winget, Windows Update, firmas Authenticode).
#if NET5_0_OR_GREATER
[assembly: System.Runtime.Versioning.SupportedOSPlatform("windows")]
#endif

// 2.0.54 (auditoría de seguridad): las funciones nativas de Windows (P/Invoke) se cargan SÓLO de System32. Sin esto, Windows buscaba la
// DLL también en la carpeta del programa: la portable corre como administrador desde donde se la deje (Descargas, un pendrive), y una
// DLL plantada ahí con el nombre de una de Windows (msi.dll, wintrust.dll, advapi32.dll…) se ejecutaba elevada (CA5392).
[assembly: System.Runtime.InteropServices.DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)]
