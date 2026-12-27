using System;

namespace GreenhouseLab;

internal static class LuckyPools {
    // Single items only, including standalone optics and one-serving rations.
    // No preset, inventory child or ammunition pack is required.
    private const string Ledx = "5c0530ee86f774697952d952";
    private const string Ophthalmoscope = "5af0534a86f7743b6f354284";
    private const string Defibrillator = "5c052e6986f7746b207bc3c9";
    private const string Saline = "59e3606886f77417674759a5";
    private const string Bloodset = "5b4335ba86f7744d2837a264";
    private const string MedTools = "619cc01e0a7c3a1a2731940c";

    private const string GraphicsCard = "57347ca924597744596b4e71";
    private const string Vpx = "5c05300686f7746dce784e5d";
    private const string Virtex = "5c05308086f7746b2101e90b";
    private const string Ssd = "590c392f86f77444754deb29";
    private const string Sas = "590c37d286f77443be3d7827";
    private const string Rfid = "5c052fb986f7746b2101e909";
    private const string MilitaryBoard = "5d0376a486f7747d8050965c";
    private const string PowerFilter = "5d0378d486f77420421a5ff4";
    private const string MilitaryCable = "5d0375ff86f774186372f685";
    private const string Components = "6389c70ca33d8c4cdf4932c6";
    private const string Tetriz = "5c12620d86f7743f8b198b72";
    private const string GreenBat = "5e2aedd986f7746d404f3aa4";
    private const string Cyclon = "5e2aee0a86f774755a234b62";
    private const string Powerbank = "5af0561e86f7745f5f3ad6ac";

    private const string Bitcoin = "59faff1d86f7746c51718c9c";
    private const string Badge = "5bc9bdb8d4351e003562b8a1";
    private const string SkullRing = "5d235a5986f77443f6329bc6";
    private const string Medallion = "5c1267ee86f77416ec610f72";
    private const string Watch = "59faf7ca86f7740dbe19f6c2";
    private const string GoldChain = "5734758f24597738025ee253";
    private const string Intel = "5c12613b86f7743bbe2c3f76";
    private const string MilitaryFlash = "62a0a16d0b9d3c46de5b6e97";
    private const string MagneticTape = "61bf7c024770ee6f9c6b8b53";
    private const string SlimDiary = "590c651286f7741e566b6461";

    private const string Ratchet = "60391afc25aff57af81f7085";
    private const string PipeWrench = "619cbfccbedcde2f5b3f7bdd";
    private const string Bulbex = "619cbfeb6b8a1b37a54eebfa";
    private const string ElitePliers = "5af04b6486f774195a3ebb49";
    private const string Firesteel = "5bc9c377d4351e3bac12251b";
    private const string SewingKit = "61bf83814088ec1a363d7097";
    private const string Kektape = "5e2af29386f7746d4159f077";
    private const string MilitaryTube = "619cbf476b8a1b37a54eebf8";
    internal const string Gold = "676900000000000000000502";

    private const string Echo1 = "6478641c19d732620e045e17";
    private const string T12W = "609bab8b455afd752b2e6138";
    private const string Elcan = "64785e7c19d732620e045e15";
    private const string Sro = "688b44cb28bf8d85cd0ff108";
    private const string Thermite = "60391a8b3364dc22b04d0ce5";
    private const string Tnt = "60391b0fb847c71012789415";
    private const string Eagle = "5d6fc78386f77449d825f9dc";
    private const string Hawk = "5d6fc87386f77449db3db94e";

    private const string Moonshine = "5d1b376e86f774252519444e";
    private const string Whiskey = "5d403f9186f7743cac3f229b";
    private const string Chocolate = "57505f6224597709a92585a9";
    private const string Coffee = "5af0484c86f7740f02001f7f";
    private const string Squash = "57347d8724597744596b4e76";
    private const string Mre = "590c5f0d86f77413997acfab";
    private const string TarCola = "57514643245977207f2c2d09";

    // Repeated indices are weights for a single draw, never extra rewards.
    // The caller handles chance, progression, grid fit and the G-02 toggle.
    private static readonly string[] Medical =
        [Ledx, Ophthalmoscope, Ophthalmoscope, Ophthalmoscope, Defibrillator, Defibrillator,
         Saline, Saline, MedTools, Bloodset];
    private static readonly string[] Computer =
        [GraphicsCard, GraphicsCard, Vpx, Vpx, Virtex, Virtex, Ssd, Sas, Rfid, MilitaryBoard];
    private static readonly string[] Safe =
        [Bitcoin, Badge, Badge, SkullRing, SkullRing, Medallion, Medallion, Watch, Watch, GoldChain, Intel, MagneticTape];
    private static readonly string[] Drawer =
        [Intel, MilitaryFlash, MagneticTape, Ssd, Sas, SlimDiary, Tetriz, GreenBat, Powerbank];
    private static readonly string[] Jacket =
        [SkullRing, GoldChain, Badge, MilitaryFlash, Ssd, MagneticTape, SlimDiary, GreenBat, Firesteel];
    private static readonly string[] Travel =
        [Watch, Medallion, Badge, GoldChain, SkullRing, Powerbank, Tetriz, Ssd, SewingKit, MagneticTape];
    private static readonly string[] Cache =
        [Intel, MilitaryFlash, Medallion, SkullRing, Virtex, PowerFilter, Cyclon, Firesteel, GreenBat, Ratchet];
    private static readonly string[] Technical =
        [PowerFilter, MilitaryBoard, MilitaryCable, Components, GreenBat, Cyclon, MilitaryFlash, Ratchet, Bulbex, ElitePliers];

    // One G-02 slot out of 128 in standard toolboxes only. All other entries are
    // normal single items, including several one-cell tools and materials.
    private static readonly string[] Tools = [Ratchet, PipeWrench, Bulbex, ElitePliers, Firesteel, Kektape, MilitaryTube, Components];
    private static readonly string[] Toolbox = BuildToolbox();
    private static string[] BuildToolbox() {
        var slots = new string[128];
        for(int i=0;i<slots.Length-1;++i)slots[i]=Tools[i%Tools.Length];
        slots[^1]=Gold;
        return slots;
    }

    private static readonly string[] Rations =
        [Moonshine, Whiskey, Chocolate, Coffee, Squash, Mre, TarCola, Chocolate, Coffee, Squash];
    private static readonly string[] Optics =
        [Echo1, T12W, T12W, Elcan, Elcan, Elcan, Sro, Sro];
    private static readonly string[] AmmunitionSupplies = [Eagle, Hawk, Thermite, Tnt];
    private static readonly string[] GrenadeSupplies = [Tnt, Tnt, Thermite, Eagle, Hawk];

    // Shared lookup tables. Do not shuffle or edit the array returned here.
    internal static string[] For(string templateId) => templateId switch {
        "5909d24f86f77466f56e6855" or // bag_med
        "61aa1ead84ea0800645777fd" or // bag_med_rich
        "6a6a5d72aea4403293078e59" or // bag_med_lift
        "5909d4c186f7746ad34e805a" or // bag_medkit
        "5d6fe50986f77449d97f7463" or // crate_med
        "6a8d772580569cbd9a0332be" => Medical, // crate_med_lock

        "59139c2186f77411564f8e42" => Computer, // furn_pc

        "578f8782245977354405a1e3" or // safe_std
        "6a6a4c751cac0620b20ad5fb" or // safe_std_lift
        "64d11702dd0cd96ab82c3280" or // safe_bank
        "66acff0a1d8e1083b303f5af" => Safe, // safe_bank_rich

        "578f87b7245977356274f2cd" => Drawer, // furn_drawer

        "578f8778245977358849a9b5" or // cloth_jacket
        "67adf4a95247ac91530fcec7" => Jacket, // cloth_jacket_labyrinth

        "578f87a3245977356274f2cb" or // bag_sport
        "61aa1e9a32a4743c3453d2cf" or // bag_sport_rich
        "5c052cea86f7746b2101e8d8" => Travel, // bag_suitcase

        "5d6d2bb386f774785b07a77a" or // cache_barrel
        "5d6d2b5486f774785c2ba8ea" or // cache_wood
        "5d07b91b86f7745a077a9432" => Cache, // spec_boss

        "5d6fd45b86f774317075ed43" or // crate_tech
        "6a8d758da91ec469b7006699" or // crate_tech_lock
        "67adf5f7adc1f43b0702b826" => Technical, // crate_tech_labyrinth

        "5909d50c86f774659e6aaebe" => Toolbox, // bag_tool
        "67adf54d1c58bd68b2002ff0" => Tools, // bag_tool_labyrinth

        "5d6fd13186f77424ad2a8c69" or // crate_food
        "6a8d775c1bfd020505051676" => Rations, // crate_food_lock

        "578f87ad245977356274f2cc" or // crate_weapon_wood
        "6a8d777cac12ffbbc2013fe3" or // crate_weapon_wood_lock
        "67adf4db515e3dd542077a1d" or // crate_weapon_wood_labyrinth
        "5909d5ef86f77467974efbd8" or // crate_weapon_long
        "5909d76c86f77471e53d2adf" or // crate_weapon_long_lg
        "5909d7cf86f77470ee57d75a" or // crate_weapon_sqr_black
        "5909d89086f77472591234a0" or // crate_weapon_sqr_green
        "6a6a4c0152af1d96d90e9b2f" => Optics, // crate_weapon_sqr_green_lift

        "5909d45286f77465a8136dc6" or // crate_ammo
        "67adf4b81c58bd68b2002fec" or // crate_ammo_labyrinth
        "6aa31b9cc7786a441c08d085" => AmmunitionSupplies, // furn_gunsafe_ammo_rich

        "5909d36d86f774660f0bb900" or // crate_grenade
        "67adf4eb110ba15da90c6413" => GrenadeSupplies, // crate_grenade_labyrinth

        _ => Array.Empty<string>()
    };
}
