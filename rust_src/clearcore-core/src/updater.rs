use std::fs;
use std::path::PathBuf;
use std::time::Duration;

use reqwest::blocking::Client;
use serde::Deserialize;

use crate::models::{
    AppUpdateInfo, CURRENT_VERSION, LATEST_RELEASE_API, LATEST_RELEASE_WEB,
};

#[derive(Debug, Deserialize)]
struct GitHubAsset {
    name: Option<String>,
    browser_download_url: Option<String>,
}

#[derive(Debug, Deserialize)]
struct GitHubRelease {
    tag_name: Option<String>,
    html_url: Option<String>,
    assets: Option<Vec<GitHubAsset>>,
}

fn parse_semver_tuple(v: &str) -> Option<(u32, u32, u32, u32)> {
    let clean = v.trim().trim_start_matches(['v', 'V']);
    let core = clean.split(['-', '+']).next().unwrap_or(clean);
    let mut parts = core.split('.');
    let major = parts.next()?.parse::<u32>().ok()?;
    let minor = parts.next().unwrap_or("0").parse::<u32>().ok()?;
    let patch = parts.next().unwrap_or("0").parse::<u32>().ok()?;
    let build = parts.next().unwrap_or("0").parse::<u32>().ok()?;
    Some((major, minor, patch, build))
}

pub fn check_for_updates() -> AppUpdateInfo {
    let mut info = AppUpdateInfo {
        update_available: false,
        check_succeeded: false,
        current_version: CURRENT_VERSION.to_string(),
        latest_version: CURRENT_VERSION.to_string(),
        download_url: String::new(),
        release_url: LATEST_RELEASE_WEB.to_string(),
        error_message: String::new(),
    };

    let Ok(client) = Client::builder()
        .timeout(Duration::from_secs(10))
        .user_agent(format!("ClearCore-Updater/{CURRENT_VERSION}"))
        .build()
    else {
        info.error_message = "HTTP client initialization failed".to_string();
        return info;
    };

    let mut remote_tag = String::new();
    let mut download_url = String::new();

    match client
        .get(LATEST_RELEASE_API)
        .header("Accept", "application/vnd.github+json")
        .send()
        .and_then(|r| r.error_for_status())
    {
        Ok(resp) => {
            if let Ok(rel) = resp.json::<GitHubRelease>() {
                if let Some(tag) = rel.tag_name {
                    remote_tag = tag;
                }
                if let Some(url) = rel.html_url {
                    info.release_url = url;
                }
                if let Some(assets) = rel.assets {
                    for asset in assets {
                        let name = asset.name.as_deref().unwrap_or("");
                        if name.eq_ignore_ascii_case("ClearCore.exe")
                            || name.eq_ignore_ascii_case("Savero.exe")
                        {
                            download_url = asset.browser_download_url.unwrap_or_default();
                            break;
                        }
                    }
                }
            }
        }
        Err(e) => {
            info.error_message = e.to_string();
        }
    }

    // Fallback via HEAD redirect if API rate-limited
    if remote_tag.is_empty() || download_url.is_empty() {
        if let Ok(resp) = client.head(LATEST_RELEASE_WEB).send() {
            let final_url = resp.url().as_str().to_string();
            if let Some(idx) = final_url.to_ascii_lowercase().find("/releases/tag/") {
                let tail = &final_url[idx + "/releases/tag/".len()..];
                let tag_part = tail.split('?').next().unwrap_or(tail).trim_matches('/');
                if !tag_part.is_empty() {
                    let tag_s = tag_part.to_string();
                    remote_tag = tag_s.clone();
                    info.release_url = final_url.clone();
                    download_url = format!(
                        "https://github.com/CClearHub/ClearCore/releases/download/{tag_s}/ClearCore.exe"
                    );
                    info.error_message.clear();
                }
            }
        }
    }

    if !remote_tag.is_empty() {
        let clean = remote_tag.trim().trim_start_matches(['v', 'V']).to_string();
        info.latest_version = clean.clone();
        info.download_url = download_url.clone();
        info.check_succeeded = true;

        if let (Some(loc), Some(rem)) = (
            parse_semver_tuple(CURRENT_VERSION),
            parse_semver_tuple(&clean),
        ) {
            info.update_available = rem > loc && !download_url.is_empty();
        }
    }

    info
}

/// Downloads an updated binary to `%TEMP%\ClearCore_update.exe` and writes the swap script
/// `%TEMP%\clearcore_apply_update.bat`, returning the script path ready to launch on exit.
pub fn download_and_prepare_update(download_url: &str) -> Result<PathBuf, String> {
    if download_url.trim().is_empty() {
        return Err("Download URL is empty.".to_string());
    }
    let current_exe = std::env::current_exe().map_err(|e| e.to_string())?;
    let exe_dir = current_exe
        .parent()
        .map(|p| p.to_string_lossy().to_string())
        .unwrap_or_default();
    let temp_exe = std::env::temp_dir().join("ClearCore_update.exe");
    let bat_path = std::env::temp_dir().join("clearcore_apply_update.bat");

    let _ = fs::remove_file(&temp_exe);

    let client = Client::builder()
        .timeout(Duration::from_secs(60))
        .user_agent(format!("ClearCore-Updater/{CURRENT_VERSION}"))
        .build()
        .map_err(|e| e.to_string())?;
    let resp = client
        .get(download_url)
        .send()
        .and_then(|r| r.error_for_status())
        .map_err(|e| e.to_string())?;
    let bytes = resp.bytes().map_err(|e| e.to_string())?;
    if bytes.len() < 100_000 {
        return Err("Downloaded file is incomplete or corrupted.".to_string());
    }
    fs::write(&temp_exe, &bytes).map_err(|e| e.to_string())?;

    let cur_s = current_exe.to_string_lossy();
    let tmp_s = temp_exe.to_string_lossy();
    let bat = format!(
        "@echo off\r\n\
         chcp 65001 > nul\r\n\
         set /a tries=0\r\n\
         :retry\r\n\
         set /a tries+=1\r\n\
         ping 127.0.0.1 -n 2 > nul\r\n\
         move /y \"{tmp_s}\" \"{cur_s}\" > nul 2>&1\r\n\
         if errorlevel 1 (\r\n\
           if %tries% GEQ 30 goto fail\r\n\
           goto retry\r\n\
         )\r\n\
         start \"\" /D \"{exe_dir}\" \"{cur_s}\"\r\n\
         del \"%~f0\"\r\n\
         exit /b 0\r\n\
         :fail\r\n\
         start \"\" /D \"{exe_dir}\" \"{cur_s}\"\r\n\
         del \"%~f0\"\r\n"
    );
    fs::write(&bat_path, bat.as_bytes()).map_err(|e| e.to_string())?;
    Ok(bat_path)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn parse_semver_tuple_handles_valid_and_invalid_tags() {
        assert_eq!(parse_semver_tuple("2.0.0"), Some((2, 0, 0, 0)));
        assert_eq!(parse_semver_tuple("v2.1.3"), Some((2, 1, 3, 0)));
        assert_eq!(parse_semver_tuple("V2.1.3.4"), Some((2, 1, 3, 4)));
        assert_eq!(parse_semver_tuple("2.0.1-beta"), Some((2, 0, 1, 0)));
        assert_eq!(parse_semver_tuple("invalid"), None);
        assert_eq!(parse_semver_tuple(""), None);
    }
}
