# Home Assistant

ChatMixr can show up in Home Assistant as an ESPHome device, so a dashboard, an automation or a voice assistant can pick the device your sound plays on, move the Game-to-Chat mix, and turn in-game voice chat on or off. It needs no MQTT broker and no ESPHome add-on: Home Assistant's built-in ESPHome integration finds the PC by itself.

## Set it up

1. In ChatMixr, open Settings and turn on **Let Home Assistant control ChatMixr**.
2. Make sure Windows treats your network as **Private** (Settings, Network & internet, your Wi-Fi or Ethernet connection, Network profile type). On a Public network Home Assistant can't connect, and ChatMixr's Settings page says so.
3. In Home Assistant, open Settings, Devices & services. ChatMixr appears as a discovered ESPHome device named after your PC. Select **Add**.
4. When Home Assistant asks for the encryption key, use **Copy key** in ChatMixr's Settings and paste it.

If Home Assistant doesn't find the PC by itself (it runs on another network, for example), add an ESPHome device by hand with the PC's address and the port ChatMixr's Settings page shows. ChatMixr uses port 6722 unless another program has it; then it picks a free port, keeps it, and Settings shows the new one. Home Assistant follows such a change by itself when it found the PC on its own.

The device has these entities:

| Entity | What it does |
| --- | --- |
| Output device (select) | Lists the devices ChatMixr's popup lists, in its order, and shows the one in use. Picking one is the popup's Switch to: its microphone and calls come along as they would there. A headset that is off can't be picked. Two identical headsets show as "Name" and "Name (2)". |
| Game-Chat mix (number) | The mix of the device in use, from -100 (all game) to 100 (all chat), 0 being balanced. On a headset with a ChatMix wheel, the wheel sets the mix: the number shows it and ignores changes. |
| In-game voice chat (switch) | The popup's in-game voice chat switch. Listed only while VB-Cable is installed. |
| Auto-switch headsets (switch) | Settings' "Switch devices when a headset turns on or off". |

Home Assistant builds the entity ids from the device's name and area, for example `select.office_chatmixr_output_device` for a PC in the Office area. Find yours on the device page, and use it in place of that id in the examples below.

When the device list changes (a device is added, removed, renamed or hidden), Home Assistant reconnects to read it, which takes about 10 seconds. **New key**, in ChatMixr's Settings, makes Home Assistant ask for the key again and keeps the same device and entities.

## A card for your dashboard

This tile shows the device in use. Pick another from its list, and drag the slider under it to move the mix. Add it with a dashboard's **Add card**, **Manual**, and paste:

```yaml
type: vertical-stack
cards:
  - type: tile
    entity: select.office_chatmixr_output_device
    name: PC sound
    icon: mdi:speaker
    features_position: inline
    features:
      - type: select-options
  - type: tile
    entity: number.office_chatmixr_game_chat_mix
    name: Game - Chat
    features:
      - type: numeric-input
        style: slider
```

## An automation: sound to the TV

This automation sends the PC's sound to the TV while the TV is on with the PC's input selected, and back to the headset when the TV turns off or changes input. Change the marked values to your TV's media player, the TV's name for the PC's input, and the names Home Assistant lists for your two devices.

```yaml
alias: "ChatMixr: sound follows the TV"
mode: restart
triggers:
  - trigger: state
    entity_id: media_player.living_room_tv
    to: null
  - trigger: state
    entity_id: media_player.living_room_tv
    attribute: source
actions:
  # The TV reports power and input a moment apart; restart mode keeps only the last change.
  - delay:
      seconds: 3
  - variables:
      wanted: >-
        {{ 'LG TV' if not is_state('media_player.living_room_tv', ['off', 'unavailable', 'unknown'])
           and state_attr('media_player.living_room_tv', 'source') == 'PC' else 'Headphones' }}
  - if:
      - condition: template
        value_template: >-
          {{ states('select.office_chatmixr_output_device') not in ['unavailable', 'unknown', wanted] }}
    then:
      - action: select.select_option
        target:
          entity_id: select.office_chatmixr_output_device
        data:
          option: "{{ wanted }}"
```

## Privacy

Everything stays on your local network: ChatMixr announces the PC there and accepts connections on its port, encrypted with your key, and sends nothing to the internet. Turning the setting off stops both. The [privacy policy](https://www.dynamic-solutions.ca/privacy/chatmixr) has the details.
