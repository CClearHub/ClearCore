use std::path::{Path, PathBuf};

use clearcore_win::known_folders;

use crate::models::{AppConfig, RedirectRule};

/// Replaces invalid filename characters with `_` matching `BackupEngine.SanitizeFileName`.
pub fn sanitize_file_name(name: &str) -> String {
    let invalid = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];
    let mut out = String::with_capacity(name.len());
    for ch in name.chars() {
        if invalid.contains(&ch) || ch.is_control() {
            out.push('_');
        } else {
            out.push(ch);
        }
    }
    let trimmed = out
        .trim_start_matches(char::is_whitespace)
        .trim_end_matches(|c: char| c.is_whitespace() || c == '.');
    if trimmed.is_empty() {
        return "Item".to_string();
    }
    let upper = trimmed.to_ascii_uppercase();
    let is_reserved = matches!(
        upper.as_str(),
        "CON"
            | "PRN"
            | "AUX"
            | "NUL"
            | "COM1"
            | "COM2"
            | "COM3"
            | "COM4"
            | "COM5"
            | "COM6"
            | "COM7"
            | "COM8"
            | "COM9"
            | "LPT1"
            | "LPT2"
            | "LPT3"
            | "LPT4"
            | "LPT5"
            | "LPT6"
            | "LPT7"
            | "LPT8"
            | "LPT9"
    );
    if is_reserved {
        format!("_{trimmed}")
    } else {
        trimmed.to_string()
    }
}

/// Case-insensitive substring replacement matching C# `ReplaceCaseInsensitive`.
pub fn replace_case_insensitive(input: &str, search: &str, replacement: &str) -> String {
    if input.is_empty() || search.is_empty() {
        return input.to_string();
    }
    let lower_in = input.to_lowercase();
    let lower_search = search.to_lowercase();
    if lower_in.chars().count() == input.chars().count() && input.is_ascii() && search.is_ascii() {
        let mut out = String::with_capacity(input.len());
        let mut idx = 0usize;
        while let Some(found) = lower_in[idx..].find(&lower_search) {
            let abs = idx + found;
            out.push_str(&input[idx..abs]);
            out.push_str(replacement);
            idx = abs + search.len();
        }
        out.push_str(&input[idx..]);
        return out;
    }

    // Unicode-safe case-insensitive scan by char boundaries
    let in_chars: Vec<(usize, char)> = input.char_indices().collect();
    let search_lower_chars: Vec<char> = lower_search.chars().collect();
    if search_lower_chars.is_empty() {
        return input.to_string();
    }

    let mut out = String::with_capacity(input.len());
    let mut ci = 0usize;
    while ci < in_chars.len() {
        let mut matched = false;
        if ci + search_lower_chars.len() <= in_chars.len() {
            matched = true;
            for (offset, expected) in search_lower_chars.iter().enumerate() {
                let actual = in_chars[ci + offset].1;
                if actual.to_lowercase().next() != Some(*expected) {
                    matched = false;
                    break;
                }
            }
        }
        if matched {
            out.push_str(replacement);
            ci += search_lower_chars.len();
        } else {
            out.push(in_chars[ci].1);
            ci += 1;
        }
    }
    out
}

pub fn has_path_prefix(full_path: &str, prefix: &str) -> bool {
    strip_path_prefix_ci(full_path, prefix).is_some()
}

/// Strips `prefix` from `full_path` case-insensitively on a path-segment boundary,
/// returning the remaining slice at a valid UTF-8 char boundary.
pub fn strip_path_prefix_ci<'a>(full_path: &'a str, prefix: &str) -> Option<&'a str> {
    if full_path.is_empty() || prefix.is_empty() {
        return None;
    }
    let pre_norm = prefix.replace('/', "\\");
    let pre_trimmed = pre_norm.trim_end_matches('\\');
    if pre_trimmed.is_empty() {
        return None;
    }

    let mut f_iter = full_path.char_indices();
    for p_ch in pre_trimmed.chars() {
        let (_, f_ch) = f_iter.next()?;
        let f_cmp = if f_ch == '/' { '\\' } else { f_ch };
        if !f_cmp.to_lowercase().eq(p_ch.to_lowercase()) {
            return None;
        }
    }

    let end_byte = f_iter.next().map_or(full_path.len(), |(idx, _)| idx);
    let rem = &full_path[end_byte..];
    if rem.is_empty() || rem.starts_with('\\') || rem.starts_with('/') {
        Some(rem)
    } else {
        None
    }
}

/// Expands Known Folder tokens (`%DOCUMENTS%`, `%SAVEDGAMES%`, `%LOCALAPPDATALOW%`, `%PUBLIC%`,
/// `%PROGRAMDATA%`, `%APPDATA%`, `%LOCALAPPDATA%`, `%USERPROFILE%`) and standard Windows `%ENV%` tokens.
pub fn expand_portable_path(raw_path: &str) -> String {
    if raw_path.trim().is_empty() {
        return raw_path.to_string();
    }
    let mut p = raw_path.trim().to_string();

    if let Ok(saved) = known_folders::saved_games_dir() {
        p = replace_case_insensitive(&p, "%SAVEDGAMES%", &saved.to_string_lossy());
    }
    if let Ok(docs) = known_folders::documents_dir() {
        p = replace_case_insensitive(&p, "%DOCUMENTS%", &docs.to_string_lossy());
    }
    if let Ok(low) = known_folders::local_appdata_low_dir() {
        let low_s = low.to_string_lossy();
        p = replace_case_insensitive(&p, "%LOCALAPPDATALOW%", &low_s);
        p = replace_case_insensitive(&p, "%LOCALAPPDATA%Low", &low_s);
    }
    if let Ok(pub_dir) = known_folders::public_dir() {
        p = replace_case_insensitive(&p, "%PUBLIC%", &pub_dir.to_string_lossy());
    }
    if let Ok(pd) = known_folders::program_data_dir() {
        p = replace_case_insensitive(&p, "%PROGRAMDATA%", &pd.to_string_lossy());
    }
    if let Ok(roam) = known_folders::roaming_appdata_dir() {
        p = replace_case_insensitive(&p, "%APPDATA%", &roam.to_string_lossy());
    }
    if let Ok(local) = known_folders::local_appdata_dir() {
        p = replace_case_insensitive(&p, "%LOCALAPPDATA%", &local.to_string_lossy());
    }
    if let Ok(prof) = known_folders::user_profile_dir() {
        p = replace_case_insensitive(&p, "%USERPROFILE%", &prof.to_string_lossy());
    }

    if p.to_ascii_lowercase().contains("%steam_userdata%") {
        if let Some(st) = crate::steam_stores::get_steam_install_path() {
            let ud = Path::new(&st).join("userdata");
            p = replace_case_insensitive(&p, "%STEAM_USERDATA%", &ud.to_string_lossy());
        }
    }
    if p.to_ascii_lowercase().contains("<steam-id>") {
        if let Some(uid) = crate::steam_stores::get_active_steam_user_id(None) {
            p = replace_case_insensitive(&p, "<steam-id>", &uid);
        }
    }

    expand_remaining_env_vars(&p)
}

fn expand_remaining_env_vars(input: &str) -> String {
    let mut out = String::with_capacity(input.len());
    let mut rest = input;
    while let Some(start) = rest.find('%') {
        out.push_str(&rest[..start]);
        let after = &rest[start + 1..];
        if let Some(end) = after.find('%') {
            let var_name = &after[..end];
            if !var_name.is_empty() && !var_name.contains('\\') && !var_name.contains('/') {
                if let Ok(val) = std::env::var(var_name) {
                    out.push_str(&val);
                    rest = &after[end + 1..];
                    continue;
                }
            }
            out.push('%');
            rest = after;
        } else {
            out.push_str(&rest[start..]);
            rest = "";
            break;
        }
    }
    out.push_str(rest);
    out
}

/// Converts a concrete path back into portable token form (`%DOCUMENTS%`, `%APPDATA%`, etc.) when possible.
pub fn convert_to_portable_path(full_path: &str) -> String {
    let norm = full_path.trim().replace('/', "\\");
    if norm.is_empty() {
        return norm;
    }

    let candidates: Vec<(String, &'static str)> = [
        (known_folders::saved_games_dir().ok(), "%SAVEDGAMES%"),
        (known_folders::documents_dir().ok(), "%DOCUMENTS%"),
        (
            known_folders::local_appdata_low_dir().ok(),
            "%LOCALAPPDATALOW%",
        ),
        (known_folders::roaming_appdata_dir().ok(), "%APPDATA%"),
        (known_folders::local_appdata_dir().ok(), "%LOCALAPPDATA%"),
        (known_folders::program_data_dir().ok(), "%PROGRAMDATA%"),
        (known_folders::public_dir().ok(), "%PUBLIC%"),
        (known_folders::user_profile_dir().ok(), "%USERPROFILE%"),
    ]
    .into_iter()
    .filter_map(|(opt, tok)| opt.map(|p| (p.to_string_lossy().trim_end_matches('\\').to_string(), tok)))
    .collect();

    for (base, token) in candidates {
        if let Some(tail) = strip_path_prefix_ci(&norm, &base) {
            return format!("{token}{tail}");
        }
    }
    norm
}

/// Applies longest-prefix matching redirect rules, optionally reversing (`target -> source`) on restore.
pub fn apply_redirects(expanded_path: &str, cfg: &AppConfig, is_restore: bool) -> String {
    if expanded_path.trim().is_empty() || cfg.redirects.is_empty() {
        return expanded_path.to_string();
    }

    let norm_target = expanded_path.replace('/', "\\");
    let mut pairs: Vec<(String, String)> = Vec::new();
    for rule in &cfg.redirects {
        if rule.source.trim().is_empty() || rule.target.trim().is_empty() {
            continue;
        }
        let src_norm = expand_portable_path(&rule.source)
            .replace('/', "\\")
            .trim_end_matches('\\')
            .to_string();
        let dst_norm = expand_portable_path(&rule.target)
            .replace('/', "\\")
            .trim_end_matches('\\')
            .to_string();
        if src_norm.is_empty() || dst_norm.is_empty() || src_norm.eq_ignore_ascii_case(&dst_norm) {
            continue;
        }
        if is_restore && cfg.reverse_redirects_on_restore {
            pairs.push((dst_norm, src_norm));
        } else {
            pairs.push((src_norm, dst_norm));
        }
    }

    pairs.sort_by_key(|a| std::cmp::Reverse(a.0.len()));

    for (from_prefix, to_prefix) in pairs {
        if let Some(rem) = strip_path_prefix_ci(&norm_target, &from_prefix) {
            return format!("{to_prefix}{rem}");
        }
    }
    expanded_path.to_string()
}

/// Remaps paths belonging to another PC's `C:\Users\<OtherUser>\...` profile into the current PC's Known Folders.
pub fn remap_legacy_cross_pc_path(path: &str) -> String {
    if path.trim().is_empty() {
        return path.to_string();
    }
    let norm = path.replace('/', "\\");

    // Check pattern `<Drive>:\Users\<UserName>\...`
    let bytes = norm.as_bytes();
    if bytes.len() >= 10
        && bytes[0].is_ascii_alphabetic()
        && bytes[1] == b':'
        && norm[2..].to_ascii_lowercase().starts_with(r"\users\")
    {
        let after_users = &norm[9..];
        let (old_user, rest) = match after_users.find('\\') {
            Some(pos) => (&after_users[..pos], &after_users[pos + 1..]),
            None => (after_users, ""),
        };
        if !old_user.eq_ignore_ascii_case("Public")
            && !old_user.eq_ignore_ascii_case("Default")
            && !old_user.eq_ignore_ascii_case("All Users")
        {
            let old_prof_len = 9 + old_user.len();
            let old_prof_root = &norm[..old_prof_len];
            if let Ok(cur_prof) = known_folders::user_profile_dir() {
                let cur_prof_s = cur_prof.to_string_lossy().to_string();
                if !old_prof_root.eq_ignore_ascii_case(&cur_prof_s)
                    && !Path::new(old_prof_root).exists()
                {
                    let rest_lower = rest.to_ascii_lowercase();
                    if rest_lower == "documents" || rest_lower.starts_with(r"documents\") {
                        if let Ok(docs) = known_folders::documents_dir() {
                            let tail = &rest["Documents".len()..];
                            return format!("{}{tail}", docs.to_string_lossy());
                        }
                    }
                    if rest_lower == "saved games" || rest_lower.starts_with(r"saved games\") {
                        if let Ok(sg) = known_folders::saved_games_dir() {
                            let tail = &rest["Saved Games".len()..];
                            return format!("{}{tail}", sg.to_string_lossy());
                        }
                    }
                    if rest_lower == r"appdata\roaming"
                        || rest_lower.starts_with(r"appdata\roaming\")
                    {
                        if let Ok(roam) = known_folders::roaming_appdata_dir() {
                            let tail = &rest[r"AppData\Roaming".len()..];
                            return format!("{}{tail}", roam.to_string_lossy());
                        }
                    }
                    if rest_lower == r"appdata\locallow"
                        || rest_lower.starts_with(r"appdata\locallow\")
                    {
                        if let Ok(low) = known_folders::local_appdata_low_dir() {
                            let tail = &rest[r"AppData\LocalLow".len()..];
                            return format!("{}{tail}", low.to_string_lossy());
                        }
                    }
                    if rest_lower == r"appdata\local" || rest_lower.starts_with(r"appdata\local\")
                    {
                        if let Ok(local) = known_folders::local_appdata_dir() {
                            let tail = &rest[r"AppData\Local".len()..];
                            return format!("{}{tail}", local.to_string_lossy());
                        }
                    }
                    return if rest.is_empty() {
                        cur_prof_s
                    } else {
                        PathBuf::from(cur_prof_s).join(rest).to_string_lossy().to_string()
                    };
                }
            }
        }
    }

    // Check Steam `...\userdata\<old_uid>\...` for cross-PC SteamID3 remapping
    if let Some(pos) = norm.to_ascii_lowercase().find(r"\userdata\") {
        let after_ud = &norm[pos + r"\userdata\".len()..];
        let (old_uid, rest) = match after_ud.find('\\') {
            Some(p) => (&after_ud[..p], &after_ud[p + 1..]),
            None => (after_ud, ""),
        };
        if !old_uid.is_empty() && old_uid.chars().all(|c| c.is_ascii_digit()) {
            if let Some(steam_path) = crate::steam_stores::get_steam_install_path() {
                if let Some(cur_uid) = crate::steam_stores::get_active_steam_user_id(Some(&steam_path))
                {
                    let old_dir = &norm[..pos + r"\userdata\".len() + old_uid.len()];
                    if !Path::new(old_dir).exists() || !old_uid.eq_ignore_ascii_case(&cur_uid) {
                        let base = Path::new(&steam_path).join("userdata").join(&cur_uid);
                        return if rest.is_empty() {
                            base.to_string_lossy().to_string()
                        } else {
                            base.join(rest).to_string_lossy().to_string()
                        };
                    }
                }
            }
        }
    }

    path.to_string()
}

pub fn make_redirect_rule(source: &str, target: &str) -> RedirectRule {
    RedirectRule {
        source: source.to_string(),
        target: target.to_string(),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn sanitize_replaces_windows_forbidden_chars() {
        assert_eq!(sanitize_file_name("Game: The <Best>?"), "Game_ The _Best__");
        assert_eq!(sanitize_file_name("   "), "Item");
        assert_eq!(sanitize_file_name("S.T.A.L.K.E.R."), "S.T.A.L.K.E.R");
        assert_eq!(sanitize_file_name("CON"), "_CON");
        assert_eq!(sanitize_file_name("nul"), "_nul");
    }

    #[test]
    fn expand_remaining_env_vars_handles_stray_percent_before_var() {
        let drive = std::env::var("SystemDrive").unwrap_or_else(|_| "C:".to_string());
        let expanded = expand_portable_path(r"D:\100% Complete\%SystemDrive%\Saves");
        assert_eq!(expanded, format!(r"D:\100% Complete\{drive}\Saves"));
    }

    #[test]
    fn convert_to_portable_path_handles_cyrillic_and_mixed_case() {
        if let Ok(docs) = known_folders::documents_dir() {
            let docs_s = docs.to_string_lossy().to_string();
            let sample = format!(r"{docs_s}\Мои Игры\Сохранения\slot.sav");
            let portable = convert_to_portable_path(&sample);
            assert_eq!(portable, r"%DOCUMENTS%\Мои Игры\Сохранения\slot.sav");
        }
    }

    #[test]
    fn apply_redirects_handles_cyrillic_spaces_and_reverse() {
        let mut cfg = AppConfig::default();
        cfg.redirects.push(make_redirect_rule(
            r"D:\Мои Игры\Сейвы",
            r"E:\Новый Диск\Архив Игр",
        ));
        cfg.reverse_redirects_on_restore = true;

        let forward = apply_redirects(r"D:\Мои Игры\Сейвы\Ведьмак 3\slot.sav", &cfg, false);
        assert_eq!(forward, r"E:\Новый Диск\Архив Игр\Ведьмак 3\slot.sav");

        let reversed = apply_redirects(&forward, &cfg, true);
        assert_eq!(reversed, r"D:\Мои Игры\Сейвы\Ведьмак 3\slot.sav");
    }

    #[test]
    fn expand_portable_path_resolves_known_tokens() {
        let docs_expanded = expand_portable_path(r"%DOCUMENTS%\Мои сохранения\Game 1");
        assert!(!docs_expanded.contains("%DOCUMENTS%"));
        assert!(docs_expanded.ends_with(r"\Мои сохранения\Game 1"));

        let sg_expanded = expand_portable_path(r"%SAVEDGAMES%\Test Game");
        assert!(!sg_expanded.contains("%SAVEDGAMES%"));
        assert!(sg_expanded.ends_with(r"\Test Game"));
    }

    #[test]
    fn remap_cross_pc_user_profile_works() {
        let foreign = r"C:\Users\NonExistentUser_ClearCore_9999\Documents\My Games\Fallout 4";
        let remapped = remap_legacy_cross_pc_path(foreign);
        let expected_docs = known_folders::documents_dir()
            .expect("docs")
            .to_string_lossy()
            .to_string();
        assert_eq!(remapped, format!(r"{expected_docs}\My Games\Fallout 4"));
    }
}
