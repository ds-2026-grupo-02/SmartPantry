namespace SmartPantry.Permissions;

public static class SmartPantryPermissions
{
    public const string GroupName = "SmartPantry";

    public static class Metricas
    {
        public const string Default = GroupName + ".Metricas";
        public const string VerCatalogoExterno = Default + ".CatalogoExterno";
    }

    public static class Productos
    {
        public const string Default = GroupName + ".Productos";
        public const string Admin = Default + ".Admin";
    }
}