# API coverage: `tia` compared with TIA Scripting Python 1.4.3

Reference: `109742322_TIA_Scripting_Python_DOC_V143_en.pdf`, chapter 2 (function list). The 13 entries of section 2.6 (enumerations) are not functions and are not counted. Assessed against commit `7c5c517` plus the download answers added after it.

## Verdict

**No, `tia` does not implement all features.** Of 538 documented functions, 76 are covered, 14 partly and 448 are missing.

| Counting | Functions | Full | Partial | Missing | Full or partial |
|---|--:|--:|--:|--:|--:|
| All functions | 538 | 76 | 14 | 448 | 17% |
| Without generic property and identifier accessors | 403 | 76 | 14 | 313 | 22% |

Of the 90 covered or partly covered functions, 50 were exercised in the live test and 40 were not.

How to read this:

- A function counts as covered when a `tia` command gives the same result. `tia` is a command line, not an object library, so names and signatures differ.
- **Full** means the main use works; **partial** means a named limitation; **missing** means no command does it. Editing an exported file and importing it again does not count.
- The percentages count functions, not how often each is needed. HMI and libraries are large and entirely absent.
- "Live test" means a command ran against TIA Portal V21 on a throwaway project with one CPU 1511. It does not mean every option was tried.

## By area

| Area | Functions | Full | Partial | Missing | Full or partial |
|---|--:|--:|--:|--:|--:|
| PLC and software units | 57 | 17 | 2 | 38 | 33% |
| PLC objects | 153 | 14 | 2 | 137 | 10% |
| Download configuration | 35 | 28 | 1 | 6 | 83% |
| Execution results | 6 | 3 | 3 | 0 | 100% |
| Session, portal, installed products | 33 | 8 | 2 | 23 | 30% |
| Project | 41 | 3 | 3 | 35 | 15% |
| Devices and modules | 16 | 3 | 1 | 12 | 25% |
| HMI | 97 | 0 | 0 | 97 | 0% |
| Libraries | 74 | 0 | 0 | 74 | 0% |
| Project server | 12 | 0 | 0 | 12 | 0% |
| Test Suite | 14 | 0 | 0 | 14 | 0% |

## Gaps that matter most for PLC work

Ordered by my judgement of value for a code-centred workflow, not by the manual.

| # | Gap | Effect today |
|--:|---|---|
| 1 | A tested download | `download` can answer the questions of a PLC download, but has never run against a PLC or PLCSIM. |
| 2 | Going online, online state, compare with online | No way to check what the PLC runs against the project. |
| 3 | Project protection (UMAC credentials) | `tia` cannot open a user-protected project itself; `--attach` to one already open in TIA may work (not tried). |
| 4 | Software unit create, compile, configuration export and import | Units can be read and filled, but a project with units cannot be rebuilt from an export. |
| 5 | Delete, and compile of a single block or type | Removing an object needs the TIA window. |
| 6 | Watch and force tables, technology objects, system blocks, constants and single tags | Not listed or exported; a full PLC export is incomplete without them. |
| 7 | Generic get and set of properties | Many small functions of the manual have no equivalent; one `get`/`set` command would cover most. |
| 8 | Libraries | No reuse of types or master copies. |
| 9 | HMI | No HMI work at all. |
| 10 | Safety, project server, Test Suite | Needed only for those setups. |

Options that exist in the official tool and are fixed in `tia`: imports always override, XML exports always include defaults, and archives are always compressed.

## Example workflows shipped with the official tool

| Script | With `tia` |
|---|---|
| `export_plc.py` | Mostly: tags, types, blocks and SCL sources. Software unit configuration is not exported. |
| `import_plc.py` | Partly: types, tags, blocks. It cannot create software units or import their configuration. |
| `attacher.py` | Partly: `--attach` and `project info`; it cannot open the device editor. |
| `get_products.py` | No. |
| `export_hmi.py` | No. |
| `export_library.py` | No. |

## In `tia` but not in the function list

`catalog` (hardware catalog search), `device add` (create a station from a type identifier),
`source import` (create blocks from text files on disk), `source export` of several objects
into one file with dependencies, `interfaces`, and `shell`.

## Not verified by any live test

`download`, `project retrieve`, `--attach`, `--ui`, `--upgrade`, `tags import`, `--name`,
and `--unit` against a project that has software units.

## Every function

### PLC and software units

#### 2.4 Plc (12 of 37)

| Function | Status | Live test | `tia` |
|---|---|---|---|
| `get_name` | Full | yes | `project info` |
| `download` | Partial | no | `download`; no R/H systems |
| `get_plc_tag_tables` | Full | yes | `tags list` |
| `compile_hardware` | Full | yes | `compile --hardware` |
| `compile_software` | Full | yes | `compile` |
| `get_program_blocks` | Full | yes | `blocks list` |
| `get_user_data_types` | Full | yes | `types list` |
| `get_software_units` | Full | yes | `units list` (test project had no units) |
| `import_blocks` | Full | yes | `blocks import`, `types import`; always overrides |
| `import_plc_tags` | Full | no | `tags import`; always overrides |
| `import_data_types` | Full | yes | `blocks import`, `types import`; always overrides |
| `get_download_configuration` | Partial | yes | `interfaces` lists targets; choices are `download` options |

Missing: `open_device_editor`, `get_online_state`, `go_offline`, `go_online`, `download_to_memory_card`, `update_module_description`, `upgrade_hardware`, `compare_to_online`, `get_system_blocks`, `get_external_sources`, `get_force_tables`, `get_watch_tables`, `get_technology_objects`, `get_safety_administration`, `import_technology_objects`, `import_watch_tables`, `create_software_unit`, `safety_print`, `export_cfc_charts`, `import_cfc_charts`, `get_property`, `get_properties`, `set_property`, `get_identifier`, `create_master_copy`

#### 2.35 SoftwareUnit (7 of 20)

| Function | Status | Live test | `tia` |
|---|---|---|---|
| `get_name` | Full | yes | `units list` |
| `get_plc_tag_tables` | Full | no | `... list --unit` |
| `get_program_blocks` | Full | no | `... list --unit` |
| `get_user_data_types` | Full | no | `... list --unit` |
| `import_blocks` | Full | no | `... import --unit` |
| `import_plc_tags` | Full | no | `... import --unit` |
| `import_data_types` | Full | no | `... import --unit` |

Missing: `compile`, `export_configuration`, `import_configuration`, `get_system_blocks`, `get_external_sources`, `get_named_value_types`, `export_cross_references`, `get_property`, `get_properties`, `delete`, `set_property`, `get_identifier`, `create_master_copy`

### PLC objects

#### 2.28 ExternalSource (2 of 8)

| Function | Status | Live test | `tia` |
|---|---|---|---|
| `block_gen` | Partial | yes | `source import <file>`; not for a source already in the project |
| `delete` | Partial | yes | imported sources are removed unless `--keep` |

Missing: `get_name`, `get_property`, `get_properties`, `set_property`, `get_supported_export_format`, `get_identifier`

#### 2.29 ForceTable (0 of 12)

Missing: `get_name`, `get_property`, `export`, `is_consistent`, `show_in_editor`, `get_properties`, `set_property`, `get_supported_export_format`, `get_path_full`, `get_path`, `get_fingerprints`, `get_identifier`

#### 2.30 NamedValueType (0 of 3)

Missing: `get_name`, `get_namespace`, `export`

#### 2.31 PlcTag (0 of 10)

Missing: `export_cross_references`, `get_name`, `get_property`, `export`, `delete`, `get_properties`, `set_property`, `get_supported_export_format`, `get_identifier`, `create_master_copy`

#### 2.32 PlcTagTable (4 of 16)

| Function | Status | Live test | `tia` |
|---|---|---|---|
| `get_name` | Full | yes | `tags list` |
| `export` | Full | yes | `tags export` (XML) |
| `get_path_full` | Full | yes | `tags list` |
| `get_path` | Full | yes | `tags list` |

Missing: `get_property`, `get_plc_tags`, `get_user_constants`, `get_system_constants`, `show_in_editor`, `delete`, `get_properties`, `set_property`, `get_supported_export_format`, `get_fingerprints`, `get_identifier`, `create_master_copy`

#### 2.33 ProgramBlock (5 of 21)

| Function | Status | Live test | `tia` |
|---|---|---|---|
| `get_name` | Full | yes | `blocks list` |
| `export` | Full | yes | `blocks export [--format sd]`, `source export` |
| `is_consistent` | Full | yes | `blocks list` |
| `get_path_full` | Full | yes | `blocks list` |
| `get_path` | Full | yes | `blocks list` |

Missing: `get_property`, `compile`, `export_cross_references`, `show_in_editor`, `get_type_version_guid`, `get_type_guid`, `delete`, `get_properties`, `set_property`, `get_supported_export_format`, `get_fingerprints`, `is_library_type`, `set_know_how_protection`, `remove_know_how_protection`, `get_identifier`, `create_master_copy`

#### 2.34 SafetyAdministration (0 of 6)

Missing: `is_logged_on`, `is_password_set`, `get_offline_serial_number`, `export_config`, `import_config`, `login_to_safety`

#### 2.36 SystemBlock (0 of 16)

Missing: `get_name`, `get_property`, `export`, `compile`, `is_consistent`, `export_cross_references`, `show_in_editor`, `delete`, `get_properties`, `get_path_full`, `get_path`, `set_property`, `get_supported_export_format`, `get_fingerprints`, `get_identifier`, `create_master_copy`

#### 2.37 SystemConstant (0 of 6)

Missing: `export_cross_references`, `get_name`, `get_property`, `get_properties`, `set_property`, `get_identifier`

#### 2.38 TechnologyObject (0 of 15)

Missing: `get_name`, `get_property`, `export`, `compile`, `is_consistent`, `export_cross_references`, `delete`, `get_properties`, `get_path_full`, `get_path`, `set_property`, `get_supported_export_format`, `get_fingerprints`, `get_identifier`, `create_master_copy`

#### 2.39 UserConstant (0 of 9)

Missing: `export_cross_references`, `get_name`, `get_property`, `export`, `delete`, `get_properties`, `set_property`, `get_supported_export_format`, `get_identifier`

#### 2.40 UserDataType (5 of 18)

| Function | Status | Live test | `tia` |
|---|---|---|---|
| `get_name` | Full | yes | `types list` |
| `export` | Full | yes | `types export [--format sd]`, `source export` |
| `is_consistent` | Full | yes | `types list` |
| `get_path_full` | Full | yes | `types list` |
| `get_path` | Full | yes | `types list` |

Missing: `get_property`, `compile`, `export_cross_references`, `get_type_version_guid`, `get_type_guid`, `delete`, `get_properties`, `set_property`, `get_supported_export_format`, `get_fingerprints`, `is_library_type`, `get_identifier`, `create_master_copy`

#### 2.41 WatchTable (0 of 13)

Missing: `get_name`, `get_property`, `export`, `is_consistent`, `show_in_editor`, `delete`, `get_properties`, `set_property`, `get_supported_export_format`, `get_path_full`, `get_path`, `get_fingerprints`, `get_identifier`

### Download configuration

#### 2.5 DownloadConfig (29 of 35)

| Function | Status | Live test | `tia` |
|---|---|---|---|
| `set_download_options` | Full | no | `--hardware`, `--changes` |
| `set_check_before_download` | Full | no | `--answer <Question>=<choice>` |
| `set_upgrade_target_device` | Full | no | `--answer <Question>=<choice>` |
| `set_turn_off_sequence` | Full | no | `--answer <Question>=<choice>` |
| `set_overwrite_target_languages` | Full | no | `--answer <Question>=<choice>` |
| `set_downgrade_target_device` | Full | no | `--answer <Question>=<choice>` |
| `set_load_identification_data_selection` | Full | no | `--answer <Question>=<choice>` |
| `set_start_modules_selection` | Full | no | `--no-start` or `--answer` |
| `set_stop_modules_selection` | Full | no | `--allow-stop` or `--answer` |
| `set_overwrite_system_data_selection` | Full | no | `--answer <Question>=<choice>` |
| `set_protection_level_changed_selection` | Full | no | `--answer <Question>=<choice>` |
| `set_active_test_can_be_aborted_selection` | Full | no | `--answer <Question>=<choice>` |
| `set_reset_module_selection` | Full | no | `--answer <Question>=<choice>` |
| `set_different_target_configuration_selection` | Full | no | `--answer <Question>=<choice>` |
| `set_initialize_memory_selection` | Full | no | `--answer <Question>=<choice>` |
| `set_expand_download_selection` | Full | no | `--answer <Question>=<choice>` |
| `set_active_test_can_prevent_download_selection` | Full | no | `--answer <Question>=<choice>` |
| `set_target_for_software_selection` | Full | no | `--answer <Question>=<choice>` |
| `set_user_management_pre_download_selections` | Full | no | `--answer <Question>=<choice>` |
| `set_module_read_access_password` | Full | no | `TIA_PASSWORD_<Question>` |
| `set_module_write_access_password` | Full | no | `TIA_PASSWORD_<Question>` |
| `set_block_binding_password` | Full | no | `TIA_PASSWORD_<Question>` |
| `set_consistent_blocks_download_selection` | Full | no | `--answer <Question>=<choice>` |
| `set_all_blocks_download_selection` | Full | no | `--answer <Question>=<choice>` |
| `set_data_block_reinitialization_selection` | Full | no | `--answer <Question>=<choice>` |
| `set_plc_master_secret_password` | Full | no | `TIA_PASSWORD_<Question>` |
| `set_alarm_text_libraries_download_selection` | Full | no | `--answer <Question>=<choice>` |
| `set_wait_on_reboot_selection` | Full | no | `--answer <Question>=<choice>` |
| `print_config` | Partial | yes | `--list-answers` shows the choices, not the configured answers |

Missing: `set_over_write_hmi_data`, `set_fit_hmi_components`, `set_start_backup_modules_selection`, `set_stop_hsystem_selection`, `set_stop_hsystem_or_module_selection`, `set_switch_backup_to_primary_selection`

### Execution results

#### 2.27 ExecutionResult (6 of 6)

| Function | Status | Live test | `tia` |
|---|---|---|---|
| `get_result_state` | Full | yes | printed by `compile` and `download` |
| `get_all_messages` | Full | yes | printed by `compile` and `download` |
| `get_warnings` | Partial | yes | all messages printed with their state, no filter |
| `get_errors` | Partial | yes | all messages printed with their state, no filter |
| `get_information` | Partial | yes | all messages printed with their state, no filter |
| `print_result` | Full | yes | printed by `compile` and `download` |

### Session, portal, installed products

#### 2.7 Global (3 of 10)

| Function | Status | Live test | `tia` |
|---|---|---|---|
| `open_portal` | Partial | yes | started on demand; `--ui`; only the version built against |
| `attach_portal` | Full | no | `--attach <pid\|auto>` |
| `open_attach_project` | Partial | no | `-p` with `--attach`; does not search other running portals |

Missing: `get_installed_bundles`, `get_installed_products`, `set_umac_credentials`, `set_umac_credentials_by_config`, `encrypt_umac_config`, `set_logging`, `set_log_level`

#### 2.8 Portal (7 of 17)

| Function | Status | Live test | `tia` |
|---|---|---|---|
| `get_process_id` | Full | yes | `info` |
| `open_project` | Full | yes | `-p` |
| `retrieve_archive` | Full | no | `project retrieve` |
| `create_project` | Full | yes | `project new` |
| `get_project` | Full | yes | `project info` |
| `close_portal` | Full | yes | automatic at exit |
| `detach` | Full | no | automatic at exit when attached |

Missing: `open_project_with_copy`, `get_global_library_infos`, `get_global_library`, `open_global_library`, `open_global_library_with_copy`, `create_global_library`, `retrieve_archive_library`, `show_online_finger_prints`, `get_project_servers`, `add_project_server`

#### 2.9 Product (0 of 3)

Missing: `get_name`, `get_release`, `get_version`

#### 2.10 ProductBundle (0 of 3)

Missing: `get_title`, `get_release`, `get_products`

### Project

#### 2.42 Project (6 of 41)

| Function | Status | Live test | `tia` |
|---|---|---|---|
| `save` | Partial | yes | automatic after a change, or `--save`; no command of its own |
| `close` | Full | yes | automatic |
| `archive` | Partial | yes | `project archive`; compressed only |
| `get_devices` | Full | yes | `devices` |
| `get_plcs` | Full | yes | `project info` |
| `get_hmis` | Partial | yes | `devices` lists HMI stations among all others |

Missing: `get_portal`, `set_simulation_support`, `save_as`, `export_cax_data`, `import_cax_data`, `open_topology_editor`, `open_network_editor`, `get_application_tests`, `get_system_tests`, `get_rule_sets`, `get_project_library`, `web_block_generate`, `upgrade_hardware`, `sivarc_generate`, `update_module_description`, `set_virtual_plc_support`, `import_umac_config`, `export_umac_config`, `import_password_policy`, `export_password_policy`, `delete`, `start_transaction`, `end_transaction`, `update_transaction`, `get_property`, `get_properties`, `set_property`, `is_session`, `commit_and_close`, `get_identifier`, `export_project_texts`, `import_project_texts`, `import_application_tests`, `import_system_tests`, `import_rule_sets`

### Devices and modules

#### 2.1 Device (3 of 9)

| Function | Status | Live test | `tia` |
|---|---|---|---|
| `get_name` | Full | yes | `devices` |
| `compile` | Partial | yes | `compile --hardware`; only stations that hold a PLC |
| `get_modules` | Full | yes | `devices` |

Missing: `open_device_editor`, `get_property`, `get_properties`, `set_property`, `get_identifier`, `create_master_copy`

#### 2.3 Module (1 of 7)

| Function | Status | Live test | `tia` |
|---|---|---|---|
| `get_name` | Full | yes | `devices` (modules that have a type identifier) |

Missing: `compile`, `get_property`, `get_properties`, `set_property`, `get_identifier`, `create_master_copy`

### HMI

#### 2.2 Hmi (0 of 35)

Missing: `get_name`, `get_hmi_type`, `open_device_editor`, `compile_hardware`, `compile_software`, `upgrade_hardware`, `get_property`, `get_properties`, `set_property`, `get_identifier`, `get_hmi_tag_tables`, `get_screens`, `get_text_lists`, `get_scripts`, `get_alarms`, `get_alarm_classes`, `get_connections`, `get_cycles`, `get_graphic_lists`, `get_global_screen_elements`, `get_screen_overview`, `get_slide_in_screens`, `import_hmi_tags`, `import_connections`, `import_cycles`, `import_scripts`, `import_text_lists`, `import_graphic_lists`, `import_screens`, `import_popup_screens`, `import_template_screens`, `import_slidein_screens`, `import_global_elements`, `import_screen_overview`, `create_master_copy`

#### 2.11 HmiAlarm (0 of 5)

Missing: `get_name`, `get_property`, `get_properties`, `set_property`, `get_identifier`

#### 2.12 HmiAlarmClass (0 of 5)

Missing: `get_name`, `get_property`, `get_properties`, `set_property`, `get_identifier`

#### 2.13 HmiConnection (0 of 6)

Missing: `get_name`, `get_property`, `get_properties`, `set_property`, `export`, `get_identifier`

#### 2.14 HmiCycle (0 of 6)

Missing: `get_name`, `get_property`, `get_properties`, `set_property`, `export`, `get_identifier`

#### 2.15 HmiGraphicList (0 of 6)

Missing: `get_name`, `get_property`, `get_properties`, `set_property`, `export`, `get_identifier`

#### 2.16 HmiScreen (0 of 7)

Missing: `get_name`, `get_property`, `get_properties`, `set_property`, `export`, `get_identifier`, `create_master_copy`

#### 2.17 HmiScript (0 of 7)

Missing: `get_name`, `get_property`, `get_properties`, `set_property`, `export`, `get_identifier`, `create_master_copy`

#### 2.18 HmiTag (0 of 7)

Missing: `get_name`, `get_property`, `get_properties`, `set_property`, `export`, `get_identifier`, `create_master_copy`

#### 2.19 HmiTagTable (0 of 7)

Missing: `get_name`, `get_property`, `get_properties`, `set_property`, `export`, `get_identifier`, `create_master_copy`

#### 2.20 HmiTextList (0 of 6)

Missing: `get_name`, `get_property`, `get_properties`, `set_property`, `export`, `get_identifier`

### Libraries

#### 2.21 GlobalLibrary (0 of 19)

Missing: `get_name`, `save`, `get_author`, `get_path`, `is_modified`, `is_read_only`, `update_library`, `update_project`, `harmonize_project`, `archive`, `get_property`, `get_properties`, `set_property`, `clean_up`, `get_types`, `find_library_type`, `close_global_library`, `create_folder`, `delete_folder`

#### 2.22 GlobalLibraryInfo (0 of 4)

Missing: `get_name`, `get_property`, `get_properties`, `set_property`

#### 2.23 LibraryType (0 of 12)

Missing: `get_name`, `get_author`, `get_guid`, `get_versions`, `find_version`, `get_property`, `get_properties`, `set_property`, `get_path_full`, `get_path`, `get_comment`, `get_identifier`

#### 2.24 LibraryTypeVersion (0 of 19)

Missing: `get_author`, `get_guid`, `get_version_number`, `get_modified_date`, `get_state`, `get_type_object`, `get_property`, `get_properties`, `set_property`, `find_instances`, `instantiate`, `get_supported_export_format`, `export`, `edit`, `release`, `discard`, `set_as_default`, `get_comment`, `get_identifier`

#### 2.25 MasterCopy (0 of 10)

Missing: `get_name`, `get_author`, `get_creation_date`, `get_content_name`, `get_content_type`, `instantiate`, `get_property`, `get_properties`, `set_property`, `get_identifier`

#### 2.26 ProjectLibrary (0 of 10)

Missing: `get_types`, `find_library_type`, `clean_up`, `import_library_types`, `update_library`, `update_project`, `harmonize_project`, `create_folder`, `delete_folder`, `get_master_copies`

### Project server

#### 2.43 ProjectServer (0 of 12)

Missing: `get_host`, `get_port`, `get_server_name`, `print_info`, `get_property`, `get_properties`, `set_property`, `delete`, `add_project`, `create_local_session`, `get_server_project_paths`, `delete_local_session`

### Test Suite

#### 2.44 ApplicationTest (0 of 4)

Missing: `get_name`, `get_property`, `export`, `set_scope`

#### 2.45 RuleSet (0 of 3)

Missing: `get_name`, `get_property`, `export`

#### 2.46 SystemTest (0 of 7)

Missing: `get_name`, `export`, `set_scope`, `get_property`, `get_properties`, `set_property`, `get_identifier`
