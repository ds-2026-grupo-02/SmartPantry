namespace SmartPantry;

public static class SmartPantryDomainErrorCodes
{
    /* You can add your business exception error codes here, as constants */
    public const string PreferenciaNombreVacio = "SmartPantry:00001";
    public const string ProductoEnUsoEnDespensa = "SmartPantry:ProductoEnUsoEnDespensa";
    public const string PreferenciaNombreLargo = "SmartPantry:00002";
    public const string PreferenciaDuplicado = "SmartPantry:00003";
    public const string PreferenciaDemasiadosItems = "SmartPantry:00004";

    public const string ProductoCodigoBarrasDuplicado = "SmartPantry:ProductoCodigoBarrasDuplicado";
    public const string ProductoCodigoBarrasRequerido = "SmartPantry:ProductoCodigoBarrasRequerido";
    public const string ProductoNoEncontradoCatalogoExterno = "SmartPantry:ProductoNoEncontradoCatalogoExterno";
    public const string ProductoSinNombreValido = "SmartPantry:ProductoSinNombreValido";

    public const string TextoBusquedaRequerido = "SmartPantry:TextoBusquedaRequerido";
    public const string TextoBusquedaDemasiadoLargo = "SmartPantry:TextoBusquedaDemasiadoLargo";
    public const string PaginaInvalida = "SmartPantry:PaginaInvalida";
    public const string TamanioPaginaInvalido = "SmartPantry:TamanioPaginaInvalido";
    public const string VentanaPaginacionExcedida = "SmartPantry:VentanaPaginacionExcedida";

    public const string CatalogoExternoRateLimit = "SmartPantry:CatalogoExternoRateLimit";
    public const string CatalogoExternoTimeout = "SmartPantry:CatalogoExternoTimeout";
    public const string CatalogoExternoNoDisponible = "SmartPantry:CatalogoExternoNoDisponible";

    public const string RangoFechasInvalido = "SmartPantry:RangoFechasInvalido";

    public const string PerfilActualizarEmailError = "SmartPantry:PerfilActualizarEmailError";
    public const string PerfilActualizarTelefonoError = "SmartPantry:PerfilActualizarTelefonoError";
    public const string PerfilActualizarError = "SmartPantry:PerfilActualizarError";
    public const string PerfilFotoInvalida = "SmartPantry:PerfilFotoInvalida";
    public const string PerfilActualizarFotoError = "SmartPantry:PerfilActualizarFotoError";
}
