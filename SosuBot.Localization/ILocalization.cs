// ReSharper disable InconsistentNaming

namespace SosuBot.Localization;

public interface ILocalization
{
    // /start: a welcome, then the questions the bot needs answered.
    public string start_welcome { get; }
    public string start_continue { get; }
    public string start_replyStyleQuestion { get; }
    public string start_replyStyle_text { get; }
    public string start_replyStyle_pictures { get; }
    public string start_example_text { get; }
    public string start_example_pictures { get; }
    public string start_replyStyleChosen_text { get; }
    public string start_replyStyleChosen_pictures { get; }

    /// <summary>Plain text without HTML: a reply to exactly this message is taken as the player's osu! nickname.</summary>
    public string start_nicknameQuestion { get; }

    public string start_nicknamePlaceholder { get; }
    public string start_alreadyLinked { get; }
    public string start_done { get; }

    // /help: a short message with a button per category of commands.
    public string help_intro { get; }
    public string help_back { get; }
    public string help_example { get; }
    public IReadOnlyList<HelpCategory> help_categories { get; }
    public string command_lang { get; }
    public string command_last { get; }
    /// <summary>«{pp}pp if {accuracy}% FC»: the pp of /last if the play had no misses.</summary>
    public string last_ppIfFc { get; }
    /// <summary>«Global #{rank}»: a play in the beatmap's global top.</summary>
    public string last_globalRank { get; }
    public string command_set { get; }
    public string command_setMode { get; }
    public string command_score { get; }
    public string command_user { get; }
    public string command_compare { get; }
    public string command_set_usage { get; }
    public string command_mode_usage { get; }
    public string command_user_usage { get; }
    public string command_userPicture_usage { get; }
    public string command_userId_usage { get; }
    public string command_userbest_usage { get; }
    // The pictures of /userbest (worded as on the website), /lastbest and /last with several scores.
    public string userbest_title { get; }
    public string lastBest_title { get; }
    public string last_title { get; }
    public string userbest_artist { get; }
    public string userbest_weighted { get; }
    public string command_compare_usage { get; }
    public string command_score_usage { get; }
    public string command_scorePicture_usage { get; }
    public string command_exclude_usage { get; }
    public string command_include_usage { get; }
    public string command_lastPassed_usage { get; }
    public string command_lastBest_usage { get; }
    public string randomBeatmap_noCachedBeatmaps { get; }
    public string randomBeatmap_usage { get; }
    public string osuCard_usage { get; }
    public string osuCard_caption { get; }
    public string osuCard_calculationFailed { get; }
    public string videoPreview_usage { get; }
    public string videoPreview_invalidText { get; }
    public string videoPreview_scoreNotFound { get; }
    public string videoPreview_generationFailed { get; }
    public string command_chatstats_title { get; }
    public string command_chatstats_row { get; }
    public string command_chatstats_end { get; }
    public string command_excluded { get; }
    public string command_included { get; }
    public string settings { get; }
    public string settings_language_ru { get; }
    public string settings_language_en { get; }
    public string settings_language_de { get; }
    public string settings_language_changedSuccessfully { get; }
    public string send_mapInfo { get; }
    public string send_dailyStatistic { get; }
    public string daily_stats_count_scores { get; }
    public string daily_stats_max_pp { get; }
    public string daily_stats_tashkent_time { get; }
    public string waiting { get; }

    public string error_baseMessage { get; }
    public string error_userNotSetHimself { get; }
    public string error_hintReplaceSpaces { get; }
    public string error_nameIsEmpty { get; }
    public string error_modeIsEmpty { get; }
    public string error_modeIncorrect { get; }
    public string error_userNotFound { get; }
    public string error_specificUserNotFound { get; }
    public string error_userNotFoundInBotsDatabase { get; }
    public string error_noRecords { get; }
    public string error_noRankings { get; }
    public string error_argsLength { get; }
    public string error_noPreviousScores { get; }
    public string error_noBestScores { get; }
    public string error_excludeListAlreadyContainsThisId { get; }
    public string error_userWasNotExcluded { get; }
    public string error_beatmapNotFound { get; }
    public string error_mentionNotLinked { get; }
    public string error_osuServerUnavailable { get; }

    public string common_rateLimitSlowDown { get; }
    public string common_back { get; }

    public string callback_songPreviewNotFound { get; }
    public string callback_songPreviewRequestedBy { get; }
    public string callback_renderRequestNotFound { get; }
    public string callback_rendererDownloadingReplay { get; }
    public string callback_rendererDownloadingBeatmap { get; }
    public string callback_rendererInitializing { get; }
    public string callback_renderFinishedPercent { get; }
    public string callback_rendererUploadingVideo { get; }

    public string command_dailyStats_usage { get; }
    public string command_dailyStats_validDateRange { get; }
    public string command_ranking_title { get; }

    public string render_settings_title { get; }
    public string render_settings_generalVolume { get; }
    public string render_settings_musicVolume { get; }
    public string render_settings_effectsVolume { get; }
    public string render_settings_backgroundDim { get; }
    public string render_settings_pickSkin { get; }
    public string render_settings_pickCustomSkin { get; }
    public string render_settings_useSetSkin { get; }
    public string render_settings_serverOfflineUseSetSkin { get; }
    public string render_settings_privateOnly { get; }
    public string render_settings_useScrollSpeed { get; }
    public string render_settings_useCursorChange { get; }
    public string render_settings_motionBlurOnlyDanser { get; }
    public string render_settings_invalidScrollSpeed { get; }
    public string render_settings_invalidCursorSize { get; }
    public string render_settings_scrollSpeedUpdated { get; }
    public string render_settings_cursorSizeUpdated { get; }

    public string render_skin_replyToOskFile { get; }
    public string render_skin_maxSize { get; }
    public string render_skin_uploadError { get; }
    public string render_skin_uploadSuccess { get; }

    public string track_usage { get; }
    public string track_cleared { get; }
    public string track_maxPlayersPerGroup { get; }
    public string track_nowTrackingPlayers { get; }

    public string update_rateLimit { get; }
    public string update_onlyInfoAllowed { get; }
    public string update_info_header { get; }
    public string update_info_lastUpdate { get; }
    public string update_info_trackingSince { get; }
    public string update_info_trackedScoresSince { get; }
    public string update_info_lastScoreAt { get; }
    public string update_info_scoresThisMonth { get; }
    public string update_info_newTopPlaysThisMonth { get; }
    public string update_info_detailedStats { get; }
    public string update_info_lastTopScoresTitle { get; }
    public string update_info_lastTopScoresEntry { get; }

    public string calc_onlySupportsModeMaps { get; }
    public string calc_tooManyObjects { get; }
    public string calc_usage { get; }

    public string last_usage { get; }
    public string last_tooManyObjectsLimitedInfo { get; }
    public string last_humanizerCulture { get; }

    public string group_onlyForGroups { get; }
    public string group_onlyForAdmins { get; }

    /// <summary>The popup when someone who is not an admin presses the language or reply style buttons in a group.</summary>
    public string group_settingsOnlyForAdmins { get; }
    public string topicBot_usage { get; }
    public string topicBot_topicRequired { get; }
    public string topicBot_invalidTopicId { get; }
    public string topicBot_blocked { get; }
    public string topicBot_allowed { get; }
    public string topicBot_alreadyBlocked { get; }
    public string topicBot_notBlocked { get; }
    public string topicBot_noBlockedTopics { get; }
    public string topicBot_blockedTopics { get; }

    public string beatmapLeaderboard_lastBeatmapNotFound { get; }
    public string beatmapLeaderboard_failedBeatmapInfo { get; }
    public string beatmapLeaderboard_progress { get; }
    public string beatmapLeaderboard_noScoresFromChat { get; }

    public string admin_accessDenied { get; }
    public string admin_unknownCommand { get; }
    public string admin_countFormat { get; }
    public string admin_chatsSummary { get; }

    /// <summary>/score found no records: the beatmap and the player, each as a link.</summary>
    public string score_noRecords { get; }
    public string score_noLeaderboardNoOnlineScores { get; }
    public string score_replayAvailable { get; }

    public string replayRender_rateLimit { get; }
    public string replayRender_serverDown { get; }
    public string replayRender_noRenderers { get; }
    public string replayRender_scoreNotFound { get; }
    public string replayRender_scoreHasNoReplay { get; }
    public string replayRender_usage { get; }
    public string replayRender_invalidReplay { get; }
    public string replayRender_skinNotFound { get; }
    public string replayRender_beatmapNotFound { get; }
    public string replayRender_statusButton { get; }
    public string replayRender_cancelButton { get; }
    public string replayRender_settingsAd { get; }
    public string replayRender_usingExperimentalRenderer { get; }
    public string replayRender_onlineQueueSearching { get; }
    public string replayRender_noRenderersLeft { get; }
    public string replayRender_onlineQueueSearchingAgain { get; }
    public string replayRender_onlineRendererInProcess { get; }
    public string replayRender_onlineSearchingNewRenderer { get; }
    public string replayRender_timeout { get; }
    public string replayRender_onlyOsuStd { get; }
    public string replayRender_errorWithReason { get; }
    public string replayRender_finishedWithLink { get; }
    public string replayRender_cancelled { get; }
    public string replayRender_beatmapLengthTooLong { get; }

    public string postVideo_usage { get; }
    public string postVideo_youtubeQuestion { get; }
    public string postVideo_youtubeUpload { get; }
    public string postVideo_youtubeNo { get; }
    public string postVideo_youtubeDeclined { get; }
    public string postVideo_youtubeUploading { get; }
    public string postVideo_youtubeUploaded { get; }
    public string postVideo_youtubeThumbnailFailed { get; }
    public string postVideo_youtubeAlreadyUploaded { get; }
    public string postVideo_youtubeInProgress { get; }
    public string postVideo_youtubeFilesMissing { get; }
    public string postVideo_youtubeNotConfigured { get; }
    public string postVideo_youtubeFailed { get; }

    public string text_songPreviewButton { get; }
    public string text_tooManyObjectsNoPp { get; }
    public string text_beatmapLinkSkipLog { get; }

    public string render_menu_generalVolume { get; }
    public string render_menu_music { get; }
    public string render_menu_effects { get; }
    public string render_menu_background { get; }
    public string render_menu_skipIntro { get; }
    public string render_menu_skin { get; }
    public string render_menu_urBar { get; }
    public string render_menu_aimErrorCircle { get; }
    public string render_menu_motionBlur { get; }
    public string render_menu_hpBar { get; }
    public string render_menu_showPp { get; }
    public string render_menu_hitCounter { get; }
    public string render_menu_ignoreFails { get; }
    public string render_menu_video { get; }
    public string render_menu_storyboard { get; }
    public string render_menu_mods { get; }
    public string render_menu_keys { get; }
    public string render_menu_combo { get; }
    public string render_menu_leaderboard { get; }
    public string render_menu_strainGraph { get; }
    public string render_menu_beatmapColors { get; }
    public string render_menu_beatmapHitsounds { get; }
    public string render_menu_useExperimentalRenderer { get; }
    public string render_menu_resetSettings { get; }
    public string render_menu_resolution { get; }
    public string render_menu_preset { get; }
    public string render_menu_scrollSpeed { get; }
    public string render_menu_scrollDirection { get; }
    public string render_menu_cursorSize { get; }
    public string render_cancel_success { get; }

    public string userWidget_privateOnly { get; }
    public string userWidget_failed { get; }
    public string userWidget_rank { get; }
    public string userWidget_accuracy { get; }
    public string userWidget_playCount { get; }
    public string userWidget_playTime { get; }
    public string userWidget_registered { get; }
    public string userWidget_achievements { get; }
    public string userWidget_maxCombo { get; }
    public string userWidget_openProfile { get; }
    public string userWidget_hoursShort { get; }
    public string richLast_scoreButton { get; }
    public string richLast_beatmapButton { get; }
    public string richLast_completion { get; }
    public string ai_busy { get; }
    public string ai_failed { get; }
    public string ai_inDevelopment { get; }
    public string custom_usage { get; }
    public string custom_richFailed { get; }
    public string replayCard_caption { get; }
    public string replayCard_invalid { get; }
    public string replayCard_beatmapNotFound { get; }
}
