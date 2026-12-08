using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HauntedPSX.RenderPipelines.PSX.Editor;

/// <summary>
/// Menu « La Porte → Ajouter le reflet sur la clé ».
///
/// Met un reflet sur le dessus de la clé PENDUE À SA CORDE (« Clé du concierge », CleSurCorde), avec le script
/// RefletIndice (qui suit la clé, et ne flashe que quand elle pend, visible), et le matériau Assets/Materials/Reflet.mat
/// (PSX non éclairé, additif : le noir est invisible).
/// S'il reste le reflet de l'ancienne clé du décor (« Key », cachée), il est déplacé sur la clé pendue avec ses réglages.
/// Sans clé pendue dans la scène : le reflet va sur « Key ».
///
/// Marche aussi pour un autre objet : le SÉLECTIONNER dans la Hierarchy avant de lancer le menu.
/// Pour la clé sur la table de la chambre (celle que le monstre prend) : « Ajouter le reflet sur la clé de la chambre ».
/// Annulable avec Ctrl+Z. Ensuite : déplacer l'objet du reflet à l'endroit voulu sur la clé, puis Ctrl+S.
/// </summary>
public static class RefletLaPorte
{
    const string NomCle = "Key";
    const string CheminMateriau = "Assets/Materials/Reflet.mat";

    [MenuItem("La Porte/Ajouter le reflet sur la clé")]
    static void Ajouter()
    {
        GameObject cible = Selection.activeGameObject;
        if (cible == null || cible.GetComponentInChildren<Renderer>(true) == null || cible.GetComponent<RefletIndice>() != null)
        {
            CleSurCorde pendue = Object.FindFirstObjectByType<CleSurCorde>(FindObjectsInactive.Include);
            cible = pendue != null ? pendue.gameObject : TrouverDansLaScene(NomCle);
        }

        if (cible == null)
        {
            EditorUtility.DisplayDialog("La Porte",
                $"Aucun objet « {NomCle} » dans la scène, et rien de sélectionné.\n" +
                "Sélectionnez l'objet qui doit briller dans la Hierarchy, puis refaites le menu.", "OK");
            return;
        }

        Creer(cible, true);
    }

    /// <summary>
    /// Menu « La Porte → Ajouter le reflet sur la clé de la chambre » : la clé sur la table de la chambre,
    /// celle que le monstre vient prendre (« Cle De La Scene » sur MonstreDirecteur, sinon « Key » du modèle Couloir).
    /// Pas besoin de sélectionner quoi que ce soit. Le reflet flashe tant que la clé est visible :
    /// sur la table dès le début, puis dans la main du monstre, et s'arrête quand il est reparti avec.
    /// </summary>
    [MenuItem("La Porte/Ajouter le reflet sur la clé de la chambre")]
    static void AjouterCleChambre()
    {
        GameObject cible = null;
        MonstreDirecteur directeur = Object.FindFirstObjectByType<MonstreDirecteur>(FindObjectsInactive.Include);
        if (directeur != null && directeur.cleDeLaScene != null) cible = directeur.cleDeLaScene.gameObject;
        if (cible == null)
        {
            GameObject key = TrouverDansLaScene(NomCle);
            if (key != null && key.GetComponent<CleSurCorde>() == null) cible = key;
        }

        if (cible == null)
        {
            EditorUtility.DisplayDialog("La Porte",
                $"Clé de la chambre introuvable : ni « Cle De La Scene » sur MonstreDirecteur, ni « {NomCle} » dans la scène.\n" +
                "Faire d'abord « La Porte → Brancher le monstre », ou sélectionner la clé et utiliser « Ajouter le reflet sur la clé ».", "OK");
            return;
        }

        Creer(cible, false);
    }

    /// <summary>
    /// Crée le reflet sur « cible » (ou ne fait rien si elle en a déjà un).
    /// reprendreAncien : sur la clé pendue, reprendre l'ancien reflet de « Key » au lieu d'en créer un autre.
    /// </summary>
    static void Creer(GameObject cible, bool reprendreAncien)
    {
        RefletIndice[] reflets = Object.FindObjectsByType<RefletIndice>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (RefletIndice existant in reflets)
        {
            if (existant.suivre == cible.transform)
            {
                Selection.activeGameObject = existant.gameObject;
                EditorUtility.DisplayDialog("La Porte",
                    $"« {cible.name} » a déjà un reflet : « {existant.name} » (sélectionné). Rien n'a été changé.", "OK");
                return;
            }
        }

        Bounds bornes = Bornes(cible);

        Undo.SetCurrentGroupName("Ajouter le reflet");
        int groupeUndo = Undo.GetCurrentGroup();

        // L'ancien reflet de la clé du décor (« Key ») : déplacé sur la clé pendue, avec ses réglages.
        RefletIndice ancien = null;
        if (reprendreAncien && cible.GetComponent<CleSurCorde>() != null)
        {
            foreach (RefletIndice existant in reflets)
            {
                // Seulement s'il suit une « Key » cachée (l'ancien reflet du décor) : jamais celui de la clé de la chambre.
                if (existant.suivre != null && existant.suivre.name == NomCle && !existant.suivre.gameObject.activeSelf) { ancien = existant; break; }
            }
        }

        GameObject objet;
        RefletIndice reflet;
        if (ancien != null)
        {
            objet = ancien.gameObject;
            reflet = ancien;
            Undo.RecordObject(objet, "Déplacer le reflet");
            Undo.RecordObject(objet.transform, "Déplacer le reflet");
            Undo.RecordObject(reflet, "Déplacer le reflet");
            objet.name = $"Reflet ({cible.name})";
        }
        else
        {
            objet = new GameObject($"Reflet ({cible.name})");
            Undo.RegisterCreatedObjectUndo(objet, "Créer le reflet");
            reflet = objet.AddComponent<RefletIndice>();
        }

        objet.transform.position = new Vector3(bornes.center.x, bornes.max.y, bornes.center.z);   // sur le dessus
        reflet.suivre = cible.transform;
        if (reflet.materiau == null) reflet.materiau = Materiau();
        EditorUtility.SetDirty(reflet);

        Undo.CollapseUndoOperations(groupeUndo);
        Selection.activeGameObject = objet;
        EditorSceneManager.MarkSceneDirty(objet.scene);

        Debug.Log($"[Reflet] ✔ « {objet.name} » {(ancien != null ? "déplacé (ancien reflet de « Key », mêmes réglages)" : "créé")} sur « {cible.name} ». " +
                  "Déplacez-le à l'endroit voulu sur l'objet (l'étoile jaune), réglez-le dans l'Inspector, puis Ctrl+S.", objet);
    }

    static GameObject TrouverDansLaScene(string nom)
    {
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.name == nom && t.gameObject.scene.IsValid()) return t.gameObject;
        }
        return null;
    }

    /// <summary>
    /// La boîte de l'objet dans le monde, calculée à partir de ses maillages : marche aussi pour un objet caché
    /// (la clé pendue l'est jusqu'à l'étape Fin; les Renderer cachés n'ont pas de boîte).
    /// </summary>
    static Bounds Bornes(GameObject objet)
    {
        bool trouve = false;
        Bounds bornes = new Bounds(objet.transform.position, Vector3.one * 0.1f);

        foreach (MeshFilter filtre in objet.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filtre.sharedMesh == null) continue;
            Bounds local = filtre.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 coin = local.center + Vector3.Scale(local.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 monde = filtre.transform.TransformPoint(coin);
                if (!trouve) { bornes = new Bounds(monde, Vector3.zero); trouve = true; }
                else bornes.Encapsulate(monde);
            }
        }
        return bornes;
    }

    /// <summary>Matériau PSX non éclairé, transparent ADDITIF. S'il existe déjà, il est réutilisé tel quel.</summary>
    static Material Materiau()
    {
        Material materiau = AssetDatabase.LoadAssetAtPath<Material>(CheminMateriau);
        if (materiau != null) return materiau;

        materiau = new Material(Shader.Find("PSX/PSXLit"));
        materiau.SetColor("_MainColor", Color.white);
        materiau.SetFloat("_LightingMode", (float)PSXMaterialUtils.LightingMode.Unlit);
        materiau.SetFloat("_Surface", (float)PSXMaterialUtils.SurfaceType.Transparent);
        materiau.SetFloat("_Blend", (float)PSXMaterialUtils.BlendMode.Additive);
        materiau.SetFloat("_VertexColorMode", (float)PSXMaterialUtils.VertexColorMode.Disabled);
        materiau.SetFloat("_FogWeight", 0f);
        materiau.SetFloat("_AffineTextureWarpingWeight", 0f);
        PSXMaterialUtils.SetMaterialKeywords(materiau);

        AssetDatabase.CreateAsset(materiau, CheminMateriau);
        AssetDatabase.SaveAssets();
        return materiau;
    }
}
