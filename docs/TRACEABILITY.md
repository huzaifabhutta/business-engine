# Which test proves which requirement

Test names say what must be true, in plain words, and contain no requirement codes. This table is the only link between the two. `python3 plans/plan.py check` fails if a test named here does not exist.

| Requirement | Proven by |
|---|---|
| API-1 | Every_command_and_query_of_the_engine_and_its_modules_has_an_address |
| API-2 | The_api_file_matches_the_program |
| API-3 | Every_address_has_a_version_and_every_reference_can_be_followed |
| API-4 | Money_is_text_with_two_decimals_and_a_repeated_command_gives_the_same_answer, Money_and_secrets_are_described_as_text |
| API-5 | Long_lists_come_in_pages_that_all_show_the_same_moment, A_long_report_comes_in_pages_with_its_columns |
| API-6 | Two_screens_see_each_others_changes_within_a_second, A_screen_that_lost_its_connection_gets_every_change_it_missed_once_and_in_order, A_screen_without_a_stream_can_ask_every_few_seconds_instead, A_dish_that_the_owner_hides_disappears_from_the_tablets_at_once |
| ARC-1 | Engine_libraries_are_given_the_time_and_new_ids, Rules_do_not_touch_the_outside_world |
| ARC-2 | Libraries_only_refer_to_what_they_may |
| ARC-3 | Libraries_only_refer_to_what_they_may |
| ARC-4 | Engine_has_no_word_that_belongs_to_one_business_type, Engine_tables_have_no_word_that_belongs_to_one_business_type |
| ARC-5 | Only_the_command_engine_starts_a_transaction, Modules_cannot_reach_the_engines_tables, Pages_reach_the_engine_only_through_the_api |
| ARC-6 | Engine_projects_have_one_build_for_every_platform |
| ARC-7 | Package_versions_are_exact_and_in_one_file |
| CAL-1 | Rounds_halves_away_from_zero |
| CAL-2 | Random_bills_always_add_up |
| CAL-3 | Bill_discount_is_shared_exactly, Random_bills_always_add_up |
| CAL-4 | Punjab_example_is_exact |
| CAL-5 | Price_including_tax_is_split_without_changing_what_the_customer_pays |
| CAL-6 | Sindh_example_taxes_the_amount_before_discount, Tax_before_discount_also_ignores_the_line_discount |
| CAL-7 | Price_including_tax_is_refused_when_tax_comes_before_the_discount |
| CAL-8 | One_bill_can_mix_categories_and_price_types |
| CAL-9 | A_missing_rate_is_refused_and_described |
| CAL-10 | Single_returns_add_up_to_the_original, Any_sequence_of_returns_adds_up_to_the_original |
| CAL-11 | The_language_of_the_computer_changes_nothing |
| CAL-12 | Specification_example_is_500_short, Every_holder_is_closed_separately, A_full_evening_in_the_browser_ends_with_reports_that_all_agree |
| CMD-1 | A_failed_command_leaves_no_record_and_no_gap, A_program_killed_during_a_sale_never_loses_or_half_saves_one, A_sale_saves_document_cash_and_stock_together, Payments_that_differ_from_the_total_are_refused_and_nothing_is_saved |
| CMD-2 | A_repeated_command_returns_the_first_result_and_changes_nothing, The_same_command_sent_many_times_at_once_is_done_once |
| CMD-3 | A_used_command_id_with_other_content_is_refused |
| CMD-4 | Commands_sent_at_the_same_moment_are_done_one_at_a_time, Two_programs_on_one_database_also_take_turns |
| CMD-5 | A_failed_command_leaves_no_record_and_no_gap, Sites_on_one_computer_have_their_own_event_numbers |
| CMD-6 | Every_refusal_has_a_code_in_one_fixed_style |
| CMD-7 | A_module_that_fails_cancels_the_whole_command, A_module_that_takes_over_two_seconds_cancels_the_whole_command |
| CMD-8 | Nothing_inside_a_transaction_uses_the_network |
| CMD-9 | A_clock_that_was_set_back_gives_a_warning_and_is_recorded |
| DAT-1 | Rules_never_use_approximate_numbers, Refuses_more_than_two_decimal_places, Money_and_quantity_do_not_mix, Refuses_more_than_three_decimal_places_or_too_much |
| DAT-2 | Amounts_are_whole_numbers_in_the_database_and_times_are_utc, Exact_numbers_survive_the_way_to_the_database_and_back |
| DAT-3 | New_ids_are_version_7_and_sort_by_time |
| DAT-4 | Night_sales_count_towards_the_evening_before |
| DAT-5 | A_query_without_a_filter_sees_only_its_own_business, A_row_cannot_be_added_for_another_business, Every_table_belongs_to_a_business_and_has_a_protection_mark |
| DAT-6 | Finished_records_cannot_be_changed_or_deleted, Every_table_with_finished_records_is_protected |
| DAT-7 | Attributes_that_nobody_defined_are_kept |
| DAT-8 | Reports_see_a_sale_exactly_as_it_was_saved |
| DAT-9 | Urdu_names_are_saved_and_found_however_they_are_typed, Different_ways_to_type_a_word_become_the_same |
| DAT-10 | Structure_changes_work_on_two_years_of_sales, Each_step_runs_once_and_in_order, A_step_changed_after_use_is_noticed |
| MOD-1 | A_module_that_is_switched_off_is_hidden_and_shows_its_old_data_when_it_is_on_again |
| MOD-2 | A_structure_step_with_a_foreign_or_unprotected_table_is_refused, A_module_writes_together_with_the_sale_and_sees_only_its_own_business |
| MOD-3 | A_module_that_is_switched_off_is_hidden_and_shows_its_old_data_when_it_is_on_again |
| MOD-4 | A_missing_label_falls_back_to_english_and_then_to_the_engine_name, A_module_label_replaces_the_standard_one, Every_word_is_there_in_english_and_urdu, Each_person_reads_the_words_of_the_trade_in_the_language_they_chose |
| MOD-5 | A_plain_item_can_still_be_sold_and_printed, Its_tables_start_with_its_name_and_starting_again_changes_nothing, Its_tables_show_only_the_chosen_business, It_uses_nothing_of_the_engine_but_the_contracts |
| MOD-6 | A_module_for_another_engine_version_stops_the_start_with_a_clear_message |
| MOD-7 | No_module_is_loaded_from_a_file |
| OPS-1 | Logs_are_deleted_after_30_days_or_when_they_become_too_large, A_full_file_is_followed_by_another_and_a_new_day_starts_a_new_one |
| OPS-2 | The_logs_of_a_full_day_contain_every_command_but_no_pin_key_code_or_phone_number |
| OPS-6 | The_cloud_accepts_what_a_site_sent_with_every_earlier_version, A_cloud_that_is_already_newer_still_accepts_it_and_finds_no_differences, Whoever_changes_what_a_site_sends_adds_a_sample_of_it |
| PLT-1 | Every_project_targets_dotnet_10 |
| PLT-2 | Engine_projects_have_one_build_for_every_platform |
| PLT-3 | Each_step_runs_once_and_in_order, Finished_records_cannot_be_changed_or_deleted |
| PLT-4 | A_node_that_is_started_again_has_the_same_id_and_records, The_node_also_runs_as_a_program_of_its_own_and_only_listens_to_this_computer |
| PRF-1 | Sales_stay_fast_with_two_years_of_data |
| PRF-2 | A_node_with_a_large_database_starts_finds_items_and_uses_memory_within_its_limits |
| PRF-3 | A_bill_of_100_lines_takes_less_than_5_milliseconds |
| PRF-4 | Sales_stay_fast_during_a_30_day_report_and_the_closing_and_report_are_fast_too |
| PRF-5 | A_node_with_a_large_database_starts_finds_items_and_uses_memory_within_its_limits |
| PRF-6 | A_node_with_a_large_database_starts_finds_items_and_uses_memory_within_its_limits |
| PRF-9 | Sales_stay_fast_during_a_30_day_report_and_the_closing_and_report_are_fast_too |
| PRF-10 | Sales_stay_fast_with_two_years_of_data |
| QLT-2 | Warnings_are_errors_and_null_checking_is_on |
| QLT-3 | Commits_are_checked_and_plans_cannot_close_without_tests |
| QLT-4 | The_full_check_has_a_coverage_limit |
| QLT-5 | Test_runs_have_a_time_limit |
| QLT-6 | No_test_contains_the_address_of_a_tax_authority |
| RCP-1 | Receipt_content_has_no_paper_size_font_or_printer_command |
| RCP-2 | A_receipt_cannot_reach_todays_names_and_prices, A_receipt_shows_the_sale_as_it_was_saved |
| RCP-3 | Only_a_fully_paid_sale_can_exist, An_unpaid_order_has_no_receipt |
| RCP-4 | Only_the_first_copy_is_the_original_and_all_copies_are_recorded, Asking_twice_with_one_command_gives_one_copy, A_full_evening_in_the_browser_ends_with_reports_that_all_agree |
| RCP-5 | Only_the_first_copy_is_the_original_and_all_copies_are_recorded |
| RCP-7 | Each_tax_status_has_its_own_words |
| RCP-9 | Notes_are_added_without_changing_any_amount |
| RCP-10 | Jobs_wait_until_they_are_printed_also_after_a_restart, A_job_disappears_when_the_change_that_caused_it_fails, A_module_queues_jobs_together_with_the_change_that_caused_them, A_job_disappears_when_the_module_or_the_change_fails, Tickets_wait_for_the_printer_after_a_restart_and_a_possible_repeat_is_marked |
| RCP-11 | Tickets_wait_for_the_printer_after_a_restart_and_a_possible_repeat_is_marked |
| REL-1 | A_program_killed_during_a_sale_never_loses_or_half_saves_one, Sqlite_keeps_a_log_and_waits_for_the_disk |
| RPT-1 | Each_report_shows_the_figures_calculated_by_hand, The_list_has_the_reports_of_the_engine_and_its_modules_that_the_person_may_run |
| RPT-2 | Four_reports_agree_exactly_over_random_sales_and_returns |
| RPT-3 | A_sale_after_midnight_is_reported_on_the_evening_before, Night_sales_count_towards_the_evening_before |
| RPT-4 | A_closed_day_stays_the_same_after_a_later_return_and_only_the_tax_status_moves |
| RPT-6 | A_module_report_cannot_write_even_in_its_own_tables |
| RPT-7 | Clothes_are_sold_returned_and_reported_by_size, Reports_by_table_waiter_and_dish_agree_with_the_report_of_the_engine |
| RPT-8 | A_module_report_obeys_the_permission_and_the_sites_of_the_person, A_module_report_cannot_read_other_sites_than_were_allowed |
| RPT-9 | Every_value_fits_its_column |
| RPT-10 | Sales_stay_fast_during_a_30_day_report_and_the_closing_and_report_are_fast_too |
| SEC-1 | Every_command_and_query_needs_a_permission_that_an_owner_has, Only_starting_a_site_asking_for_a_device_and_settings_from_the_cloud_need_nobody_from_the_site, Queries_check_the_device_and_the_person_like_commands, Started_work_is_only_taken_off_with_permission_and_a_reason_that_the_owner_sees, An_order_with_started_work_is_only_cancelled_with_permission, Not_even_an_owner_can_send_settings_as_if_they_came_from_the_cloud |
| SEC-2 | A_new_device_can_do_nothing_until_a_manager_approves_it, A_blocked_device_is_refused_at_once, Nobody_can_take_over_a_known_device_with_another_key, A_new_tablet_asks_a_manager_approves_it_by_its_code_and_staff_sign_in |
| SEC-3 | The_right_pin_signs_in_on_this_device_until_the_code_ends, Five_wrong_pins_lock_for_five_minutes_even_after_a_restart |
| SEC-5 | Pins_are_stored_as_slow_hashes_that_differ_each_time, No_pin_key_or_code_can_be_read_in_the_database |
| SEC-6 | Nothing_is_sent_where_others_could_read_it, A_cloud_with_a_certificate_that_nobody_vouches_for_gets_nothing |
| SEC-9 | Any_changed_or_removed_entry_is_found, A_command_that_writes_no_audit_entry_is_not_saved |
| SEC-10 | The_logs_of_a_full_day_contain_every_command_but_no_pin_key_code_or_phone_number, Long_numbers_are_hidden_but_ids_stay |
| SEC-11 | Packages_are_checked_for_known_security_problems |
| SYN-1 | Thirty_days_without_internet_neither_stop_nor_slow_selling |
| SYN-2 | Records_arrive_compressed_and_both_sides_are_the_same |
| SYN-3 | Every_batch_sent_twice_and_in_mixed_order_changes_no_totals, A_connection_that_is_cut_two_hundred_times_loses_and_doubles_nothing |
| SYN-4 | The_site_program_sends_a_sale_to_the_cloud_program_within_ten_seconds |
| SYN-5 | Each_failure_makes_it_wait_longer_and_one_success_is_enough_to_recover, It_never_waits_longer_than_five_minutes_and_not_exactly_as_long_as_others |
| SYN-6 | Seven_busy_days_without_internet_are_sent_within_ten_minutes_and_all_totals_are_the_same |
| SYN-7 | A_download_that_is_cut_after_any_byte_leaves_the_old_settings_working, Settings_that_would_stop_the_site_are_refused_and_the_old_ones_stay, The_site_has_exactly_the_settings_of_the_cloud_also_after_removals_and_swapped_codes, Changes_that_are_made_at_once_never_hide_one_from_a_site_that_reads_between_them, What_a_site_changed_before_it_heard_of_the_move_never_wins_over_the_cloud |
| SYN-8 | A_record_that_was_removed_or_changed_in_the_cloud_is_found_with_its_day, The_sender_compares_once_a_day_by_itself_and_reports_differences |
| SYN-9 | Staff_see_when_the_online_copy_was_last_up_to_date, Staff_see_when_it_last_worked_how_much_waits_and_what_is_wrong |
| TAX-10 | Live_sales_need_a_confirmed_rate |
