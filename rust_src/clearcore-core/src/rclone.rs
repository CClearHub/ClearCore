use std::os::windows::process::CommandExt;
use std::path::{Path, PathBuf};
use std::process::Command;

use clearcore_win::known_folders;

use crate::config::{append_log_line, get_storage_root};
use crate::i18n::Language;
use crate::models::AppConfig;
use crate::paths::expand_portable_path;

const CREATE_NO_WINDOW: u32 = 0x0800_0000;

pub fn find_rclone_path(cfg: &AppConfig, app_dir: &Path) -> Option<PathBuf> {
    if !cfg.rclone_path.trim().is_empty() {
        let clean = expand_portable_path(cfg.rclone_path.trim().trim_matches(|c| c == '"' || c == '\''));
        let p = PathBuf::from(&clean);
        if p.is_file() {
            return Some(p);
        }
        if p.is_dir() {
            let cand = p.join("rclone.exe");
            if cand.is_file() {
                return Some(cand);
            }
        }
    }

    let mut candidates = vec![app_dir.join("rclone.exe")];
    if let Ok(roaming) = known_folders::roaming_appdata_dir() {
        candidates.push(roaming.join("ClearCore").join("rclone.exe"));
    }
    if let Some(pf) = known_folders::program_files_dir() {
        candidates.push(pf.join("rclone").join("rclone.exe"));
    }
    if let Ok(local) = known_folders::local_appdata_dir() {
        candidates.push(local.join("rclone").join("rclone.exe"));
    }

    for c in candidates {
        if c.is_file() {
            return Some(c);
        }
    }

    if let Ok(out) = Command::new("where.exe")
        .creation_flags(CREATE_NO_WINDOW)
        .arg("rclone.exe")
        .output()
    {
        if out.status.success() {
            let s = String::from_utf8_lossy(&out.stdout);
            if let Some(first) = s.lines().find(|l| !l.trim().is_empty()) {
                let p = PathBuf::from(first.trim());
                if p.is_file() {
                    return Some(p);
                }
            }
        }
    }

    None
}

pub fn get_rclone_version(rclone_exe: &Path) -> Option<String> {
    if !rclone_exe.is_file() {
        return None;
    }
    let out = Command::new(rclone_exe)
        .creation_flags(CREATE_NO_WINDOW)
        .arg("version")
        .output()
        .ok()?;
    if !out.status.success() {
        return None;
    }
    String::from_utf8_lossy(&out.stdout)
        .lines()
        .find(|l| !l.trim().is_empty())
        .map(|l| l.trim().to_string())
}

pub fn get_rclone_remotes(rclone_exe: &Path) -> Vec<String> {
    if !rclone_exe.is_file() {
        return Vec::new();
    }
    let Ok(out) = Command::new(rclone_exe)
        .creation_flags(CREATE_NO_WINDOW)
        .arg("listremotes")
        .output()
    else {
        return Vec::new();
    };
    if !out.status.success() {
        return Vec::new();
    }
    String::from_utf8_lossy(&out.stdout)
        .lines()
        .map(str::trim)
        .filter(|l| !l.is_empty())
        .map(str::to_string)
        .collect()
}

pub fn sanitize_rclone_args(raw: &str) -> String {
    let cleaned: String = raw
        .trim()
        .chars()
        .filter(|ch| !matches!(ch, '\r' | '\n' | '\0' | '&' | '|' | ';' | '>' | '<'))
        .collect();
    let trimmed = cleaned.trim();
    if trimmed.is_empty() {
        "--fast-list --ignore-checksum".to_string()
    } else {
        trimmed.to_string()
    }
}

pub fn sync_cloud(cfg: &AppConfig, app_dir: &Path, log_path: &Path, lang: Language) -> Result<String, String> {
    let is_en = lang == Language::En;
    let Some(rclone_exe) = find_rclone_path(cfg, app_dir) else {
        return Err(if is_en {
            "Cloud: rclone.exe not found."
        } else {
            "Облако: rclone.exe не найден."
        }
        .to_string());
    };

    let remote_raw = cfg.rclone_remote.trim();
    if remote_raw.is_empty()
        || remote_raw.starts_with('(')
        || remote_raw.contains('\r')
        || remote_raw.contains('\n')
    {
        return Err(if is_en {
            "Cloud: remote storage is not selected."
        } else {
            "Облако: удаленное хранилище (remote) не выбрано."
        }
        .to_string());
    }

    let local_folder = get_storage_root(cfg, app_dir);
    if !local_folder.exists() {
        return Err(if is_en {
            "Cloud: backup folder does not exist yet."
        } else {
            "Облако: папка бэкапов ещё не создана."
        }
        .to_string());
    }

    let remote_name = remote_raw.trim_end_matches(':');
    let remote_dest = format!("{remote_name}:ClearCore");
    let safe_args = sanitize_rclone_args(&cfg.rclone_args);
    let extra_args: Vec<&str> = safe_args.split_whitespace().collect();

    let _ = append_log_line(
        log_path,
        &format!("Запуск rclone sync -> {remote_dest} ({safe_args})"),
    );

    let out = Command::new(&rclone_exe)
        .creation_flags(CREATE_NO_WINDOW)
        .arg("sync")
        .arg(&local_folder)
        .arg(&remote_dest)
        .args(&extra_args)
        .output()
        .map_err(|e| format!("rclone spawn error: {e}"))?;

    if out.status.success() {
        let msg = if is_en {
            "Cloud sync completed successfully!".to_string()
        } else {
            "Облачная синхронизация завершена успешно!".to_string()
        };
        let _ = append_log_line(log_path, &msg);
        Ok(msg)
    } else {
        let err_s = String::from_utf8_lossy(&out.stderr).trim().to_string();
        let out_s = String::from_utf8_lossy(&out.stdout).trim().to_string();
        let detail = if err_s.is_empty() { out_s } else { err_s };
        let _ = append_log_line(
            log_path,
            &format!("Ошибка синхронизации rclone (code={:?}): {detail}", out.status.code()),
        );
        Err(format!(
            "{}{detail}",
            if is_en { "rclone error: " } else { "Ошибка rclone: " }
        ))
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn sanitize_rclone_args_falls_back_and_strips_metacharacters() {
        assert_eq!(sanitize_rclone_args(""), "--fast-list --ignore-checksum");
        assert_eq!(sanitize_rclone_args("   \r\n "), "--fast-list --ignore-checksum");
        assert_eq!(
            sanitize_rclone_args("--transfers=4 & calc.exe | foo; > bar\n"),
            "--transfers=4  calc.exe  foo  bar"
        );
    }
}
