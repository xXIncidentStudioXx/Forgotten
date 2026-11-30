using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Crude fiber cloth (2026-11-12 18:03, user: "Lets make crude fiber fabric armor"; chose: a set of four, worn in the cloth places - under
    /// armour - that cuts some of each blow and keeps you a little warmer, made of Crude Fiber Fabric stitched with a Short String):
    /// - the Crude Fiber Hood (the Hood place): 2 fabric and a short string (three things);
    /// - the Crude Fiber Tunic (Tunic): 4 fabric and a short string (five things - at a crafting table);
    /// - the Crude Fiber Trousers (Trousers): 3 fabric and a short string (four things);
    /// - Crude Fiber Foot Wraps (either foot wrap place, two to a stack): 1 fabric and a short string make two (two things);
    /// - Crude Fiber Gloves (either hand wrap place, two to a stack - 2026-11-13 18:40, user: "Lets make glovez too"): 1 fabric and 2 short strings make two (three things);
    ///   fingerless - over the palm and the back of the hand, a cuff at the wrist - so the fingers still close on what's held.
    /// Worn, each cuts a share of a creature's blow (Guard - the four, both wraps, 20%) and wears 1 for each blow it's in (Inventory.ClothCut);
    /// and each keeps some warmth in (Warmth - the four 1.5 steps, BodyHeat). Shown on the body (PlayerModel.PollCloth) in Weave.
    /// </summary>
    public static class CrudeCloth
    {
        public static bool Is(ItemKind k) => k == ItemKind.CrudeFiberHood || k == ItemKind.CrudeFiberTunic || k == ItemKind.CrudeFiberTrousers || k == ItemKind.CrudeFiberFootWrap || k == ItemKind.CrudeFiberGlove;
        /// <summary>The cloth places, in order: hood, tunic, trousers, left foot wrap, right foot wrap, left hand wrap, right hand wrap.</summary>
        public static readonly Inventory.Gear[] Places = { Inventory.Gear.Hood, Inventory.Gear.Tunic, Inventory.Gear.Trousers, Inventory.Gear.LeftFootWrap, Inventory.Gear.RightFootWrap, Inventory.Gear.LeftHandWrap, Inventory.Gear.RightHandWrap };
        /// <summary>Does this piece go in that place?</summary>
        public static bool FitsIn(Inventory.Gear g, ItemKind k)
        {
            switch (g)
            {
                case Inventory.Gear.Hood: return k == ItemKind.CrudeFiberHood;
                case Inventory.Gear.Tunic: return k == ItemKind.CrudeFiberTunic;
                case Inventory.Gear.Trousers: return k == ItemKind.CrudeFiberTrousers;
                case Inventory.Gear.LeftFootWrap: case Inventory.Gear.RightFootWrap: return k == ItemKind.CrudeFiberFootWrap;
                case Inventory.Gear.LeftHandWrap: case Inventory.Gear.RightHandWrap: return k == ItemKind.CrudeFiberGlove;
                default: return false;
            }
        }
        /// <summary>The share of a blow it takes, worn.</summary>
        public static float Guard(ItemKind k) => k == ItemKind.CrudeFiberHood ? 0.04f : k == ItemKind.CrudeFiberTunic ? 0.08f : k == ItemKind.CrudeFiberTrousers ? 0.05f : k == ItemKind.CrudeFiberFootWrap || k == ItemKind.CrudeFiberGlove ? 0.015f : 0f;
        /// <summary>The warmth it keeps in, in steps (BodyHeat), worn.</summary>
        public static float Warmth(ItemKind k) => k == ItemKind.CrudeFiberHood ? 0.4f : k == ItemKind.CrudeFiberTunic ? 0.6f : k == ItemKind.CrudeFiberTrousers ? 0.4f : k == ItemKind.CrudeFiberFootWrap || k == ItemKind.CrudeFiberGlove ? 0.05f : 0f;
        /// <summary>How many blows it takes before it's worn through (Durability).</summary>
        public static int Usual(ItemKind k) => k == ItemKind.CrudeFiberHood ? 40 : k == ItemKind.CrudeFiberTunic ? 70 : k == ItemKind.CrudeFiberTrousers ? 55 : k == ItemKind.CrudeFiberFootWrap || k == ItemKind.CrudeFiberGlove ? 25 : 0;
        public static string Name(ItemKind k) => k == ItemKind.CrudeFiberHood ? "Crude Fiber Hood" : k == ItemKind.CrudeFiberTunic ? "Crude Fiber Tunic" : k == ItemKind.CrudeFiberTrousers ? "Crude Fiber Trousers" : k == ItemKind.CrudeFiberGlove ? "Crude Fiber Glove" : "Crude Fiber Foot Wrap";

        static Texture2D weave, plainWeave;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { weave = plainWeave = null; }
        /// <summary>Its 64 x 64 picture: baked from its item model, folded up flat since 21:17 (ClothItemModel.Icon - 2026-11-16 21:05, user: "ok lets
        /// update the models for crude fabric to take after the on player model and up date the icons for the,"). Till then drawn flat (Claude's
        /// cloth/icons.py; those flat pictures were cut 2026-11-27).</summary>
        public static Texture2D Icon(ItemKind k) => ClothItemModel.Icon(k);
        /// <summary>The cloth as worn: Crude Fiber Fabric's own weave - the middle 24 x 24 of its texture (WovenFabricModel's), a whole number
        /// of its 4-texel repeats, so it tiles without the frayed edge rows, its light evened out row by row - with a running stitch of short
        /// string across it in the string's colours (2026-11-13 20:30, user: "Ok lets make the texture for it more like the items its made
        /// frome"; Claude's cloth/worntex.py; it was a made-up weave). At the body's skin pixel (WeavePerUnit tiles a unit).</summary>
        public static Texture2D Weave()
        {
            if (weave != null) return weave;
            weave = ModelKit.LoadPng("Crude Fiber Weave", WornPng);
            if (weave != null) { weave.filterMode = FilterMode.Point; weave.wrapMode = TextureWrapMode.Repeat; }
            return weave;
        }
        /// <summary>The same weave without the stitch - for the hood, where a row of it fell just under the top, at the back (2026-11-13 20:48, user: "Back of the top of the head has stichis that shouldent be there").</summary>
        public static Texture2D PlainWeave()
        {
            if (plainWeave != null) return plainWeave;
            plainWeave = ModelKit.LoadPng("Crude Fiber Weave (plain)", WornPlainPng);
            if (plainWeave != null) { plainWeave.filterMode = FilterMode.Point; plainWeave.wrapMode = TextureWrapMode.Repeat; }
            return plainWeave;
        }
        const string WornPlainPng = "iVBORw0KGgoAAAANSUhEUgAAABgAAAAYCAYAAADgdz34AAAE6UlEQVR42j2Vy24sSRFAT2ZW37bdb3e37dHAMGuQECM+AcQCIb7Jvwsb7lx3V2VmvGaR5u6qlKqKjIgTJ9I///aX+PaxkFNC1LicdtyXjodj6jyfttyXiqqj5lxOG+5zR9RwD/bbJ+al4e60rpyOT9znSk6FLsqUU2aaMqpORMJwRJQuAmRSChLQumJmREBEoOqI2ffz2hQzJafMVCbm2lE1yo9vp3cV53R8wiNYFiEBb29Hcko0MUSMy3lPStBlXODlsiORWGpHxDifN6ScaV3oXbmcd0wlM9UmiDgp51EWc0QME8PcaW18cNg7CViWhqih6t/P///s4dTWUQncA4+g/PKnn99TSqgKHsFp90TK4AGmxvm4IZdMa4p05XLZkXOi9ZHZ8fBEmTLSFFXjfNyRUsJ0ZJpXX1Z8+TLRxBFxHh4fWK/XzLXT1fmyXrOaVkhX7kund6PkgnlgETys1+ScUA/Mg1QS05QRVcSc8sPr6f3jY+F83JIS/Prtzlwbr+c9KY+StCY8H7eUklB35rlzOjwRHtyXSm/K6fAIOdGqUJtyPm0hQe5dISdKSeQEKScCyFMhUWhizIug7oQnbvdK60p4kPOgq3UlpYypU5siYpAzOSXKn//403sKUHHMguvlAAEqRm2N82HDVDLqo/lvL8eRiRpNlPNxSykZMcMteD5tmFYFlRFoiggigkU6Ksa2PWDqLCIj6D4wgnnuqDiuDgFL65gG7k54sLQxfPv9w/d+mRnld2/P76LGy+VALom6CKLK9Xz4pEXp3bictuSS6DKw3e0eWU2F2oSuxvm0wd3pXRFxXq8HplKY6ideYQYe1D5uSjhE0JvSRTEfmdZFEHeOZaBZu6JiqAcpZe73hqrjp0+q/vX3X+I+NwJQNfa7R+alDzeJ8Xx8QswQHa65HLfc5oppIKrsd08sS0dccYPn02a8q6Lq5JIz0zThAe6wXq1YTQV3MA/KqhCeWGahVsUAUkIj8Eis1itySagEZkEqmZwzogOK8vPv395rE96ue3LJLK3Tu/D8vGPKmY+PShD88HKklIyK0Zpw/ZzoujRaF86nLSmDGbQuHDaPAEzfbndMDTFD1ZjnNnpCoDbQbb1Rt8OOg3vBzDE3ltrpYgRABF+/fkPMOe4emKZM+vc//hrz3CEPBR92j8y1k0ioBZfThm+3GdFByPV5x+1eyWWUYfv4hbkOREUGTR/3RiIhokxO4OFod0QNgPCgidKasN8+YO7UKiy1s9s+QE7c7g0xYzUl3GzIUO2zd06rHTWYlrmj5lzPB263mdu90brycj2wLJ3WBFN4ux5ZmiAqqAZvrwdqVf739QbA5byj1k7tAsAffnrhP//9lWn+9Lub4B7c54aYYyrMS6VWQc3ZPK5Ylkbvhpqx3axptWLhmIx9oGrUrpgada5MOY19UKZMV8PMuZ735DRmQt15fTmymjJdDBXjet2Tchqu0eD5tCXcUA2W2jnunyANmkSUyVxx88/IzuN6Qk1p3XFzwhxVZ64dj4AMOSWWLnRzntRJKTO3QV/OGVLivjRMjfLj6+l9Xjrn05bAER0/fLmMHdz6UMXlNKzZu9D72GQ5MZorym7zACRUh7uu5x0lJ/Lc5NMjiakUeldas+EeD7qMkSdBF+V26wy1jL3butDEmFaFnKGrY2bkz73yGy5aUIYZTtDJAAAAAElFTkSuQmCC";
        /// <summary>The raised stitches' look (2026-11-13 21:55, user: "Lets make the stiches texture better"): a twisted cord of short string - a 4 x 4
        /// tile of diagonal twists, light to dark across each strand and a groove between, in the string's tones. Repeats, at CordPerUnit.</summary>
        public static Texture2D Cord()
        {
            if (cord != null) return cord;
            var c = new[] { new Color32(97, 89, 68, 255), new Color32(84, 76, 58, 255), new Color32(74, 67, 50, 255), new Color32(57, 51, 37, 255) };   // (muted to suit the world, 2026-11-14 - user: "lets make it fit")   // (10% darker, 2026-11-13 23:28 - user: "Lets make it all slightly darker")
            var px = new Color32[16];
            for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) px[y * 4 + x] = c[(x + y) % 4];
            cord = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "Crude Fiber Stitch Cord", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            cord.SetPixels32(px); cord.Apply(false, false);
            return cord;
        }
        static Texture2D cord;
        public const float CordPerUnit = 1f / ClothPixel / 4f;   // (tiles a unit - the cord's 4 texels each ClothPixel; 50/4 till 00:54, a texel 0.02)
        // (then muted to blend with the world - its contrast about halved round a darker middle (68,61,42), a little less yellow - the weave, the plain
        //  weave and the cord alike (2026-11-14 00:00, user: "lets make it fit" - chose "blend with the world"))
        // (then all of it - the weave, its plain twin and the cord - 10% darker, 2026-11-13 23:28, user: "Lets make it all slightly darker")
        // (the weave and its plain twin 40% brighter, all but the stitch's string texels - 2026-11-13 22:47, user: "Lets nake yhe cloth brighter")
        /// <summary>The cloth's tones, for worn gear made to go with it (2026-11-14 00:19, user: "lets try to make them go together teaxter wise"): the
        /// weave's mean colour, the stitch cord's, and how much the weave's light varies about its mean (its standard deviation over its mean).</summary>
        public static readonly Color32 WeaveTone = new Color32(67, 60, 44, 255), CordTone = new Color32(78, 71, 53, 255);
        public const float WeaveVariation = 0.131f;
        /// <summary>The cloth's pixel (2026-11-14 00:54, user: "lets make the armor pixels match the belt and back pack pixels sizes"): the worn backpack's
        /// and rope belt's texel, 0.015 (PlayerModel.BeltUnit). It was the skin's, 0.02.</summary>
        public const float ClothPixel = 0.015f;
        public const float WeavePerUnit = 1f / ClothPixel / 24f;   // (tiles a unit: the weave's 24 texels each ClothPixel; 50/24 till 00:54, a texel 0.02)
        const string WornPng = "iVBORw0KGgoAAAANSUhEUgAAABgAAAAYCAYAAADgdz34AAAFCUlEQVR42j2VS48rtxFGD8nWWy2p1dLMGE4cL4MECGwEyC6rAFlkkd80fzfZ+PqO1E2yHvSix3dHgI9iVZ36vvCff/3Uvn7MxBAQNW5Dz3OueHNMnetw5DlnVB015zYceE4VUcO9cTrumeaCu1OqMlz2PKdMDIkqShdDpOsiqk5rAcMRUaoIEAmhEYBSFTOjNWitoeqI2bf9XBQzJYZIlzqmXFE10vdvw7uKM1z2eGvMsxCAt7cLMQSKGCLGbTwRAlRZPvBy6wkE5lwRMcbxQIiRUoValdvY06VIl4sg4oQYl7KYI2KYGOZOKcuF88kJwDwXRA1V/7b/+9qbk0tFpeHe8NZIP//1x/cQAqqCt8bQ7wkRvIGpMV4OxBQpRZGq3G49MQZKXTK7nPekLiJFUTXGS08IAdMl07har1ivO4o4Is52t2Wz2TDlSlVnvdmw6lZIVZ5zpVYjxYR5w1pju9kQY0C9Yd4IKdB1EVFFzEnfvQ7vHx8z4+VICPDr1ydTLryOJ0JcSlKKcL0cSSmg7kxTZTjvad54zplalOG8gxgoWchFGYcjBIi1KsRASoEYIMRAA2KXCCSKGNMsqDvNA49nplSleSPGha5SlRAipk4uiohBjMQQSH/7yw/voYGKY9a4387QQMXIpTCeD3Qpor40/+3lsmSiRhFlvBxJKSJmuDWuw4FulVBZAnWtNVprzFJRMY5li6kziyxBTw2jMU0VFcfVocFcKqYNd6d5Yy7L8J1O22/9MjPSH96u76LGy+1MTIE8C6LKfTx/0qLUatyGIzEFqizY9v2OVZfIRahqjMMBd6dWRcR5vZ/pUiKO1wun/kCKHXgj10opSkodXdcxnE+UIpgvmZ5PJw6HHfvtjuaNXJVShPV6y2G/53YdmKaK/07VP//x55aL0IDtpuPU75jmyjQV1Jz+sOFw2CC6aE0KgVwEs/Z5fs88V375eEKD43HDZrVCVFF14vVy4HI+sN9vcIfNasWqS+x3W7abNePY0zwwT0LOyul8oO937PYbvAVWmxUxBbbrNZv1mmHoiTEiukCRfvzj23suwtv9REyRuVRqFa7Xni5GPj4yjcZ3LxdSiqgYpQj3z4nOc6FUYRyOhAhmUKpwPuwA6L4+npgaYoaqLaVRo9FQW9AttZCPizou3Atmjrkx50oVowG0xpcvXxFzLv2WrouE//77722aKsRFgs/9jilXAgG1xm048PUxIboQcr/2PJ6ZmJYyHHdrprwgKrLQ9PEsBAIiSuc0vDlaHVEDoHmjyELH6bjF3MlZmHOlP24hBh7Pgpix6gJutoihGu4sKpsratDNU0XNuY9nHo+Jx7NQqvJyPzPPdUFU4e1+YS6CqKDaeHs9k7Pyy5cHALexJ+dKrgLAn3544X///5Vu+tR3N8G98ZwKYo6pMM2ZnAU157BbMc+FWg0143jYUHLGmmOy+IGqkatiauQp08Ww+EHqIlUNM+c+nogBVA115/XlwqqLVDFUjPv9RIhh0RptXIcjzQ3Vxpwrl9MewkKTiNKZK27+GdnZbTrUlFIdN6eZo+pMueKtQYQYAnMVqjl7dUKITGWhL8YIIfCcC6ZG+v51eJ/myjgcaTiiy4Mvt8WDS1WqKLdhUc1ahVoXJ4uBpbmi9IctEFBdtOs+9qQYiFMR1BshBLqUqFUpxRbt8UaVZeQJUEV5PCrPqdBYfLdUoYjRrRIxQlXHzIifvvIbfl8dyI1OUgcAAAAASUVORK5CYII=";

    }
}
