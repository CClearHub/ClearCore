//! Public schema constants for ClearCore data/manifest.yaml and data/custom_manifest.yaml.

pub const MANIFEST_PLACEHOLDERS: &[&str] = &[
    "<home>",
    "<winDocuments>",
    "<winSavedGames>",
    "<winAppData>",
    "<winLocalAppData>",
    "<winLocalAppDataLow>",
    "<winProgramData>",
    "<winPublic>",
    "<base>",
    "<root>/userdata/<storeUserId>",
];

#[derive(Debug, Default)]
pub struct ManifestEntry {
    pub name: String,
    pub files: Vec<String>,
    pub registry: Vec<String>,
    pub install_dir: Vec<String>,
    pub steam_id: Option<u64>,
}
