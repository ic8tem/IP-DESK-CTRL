Archivio APT di IP-DESK-CTRL 0.7.4 (Debian, Ubuntu, Mint, Raspberry Pi OS).
Il pacchetto .deb lo aggiunge da solo; a mano:
    sudo curl -fsSLo /usr/share/keyrings/ip-desk-ctrl-archive-keyring.gpg https://raw.githubusercontent.com/ic8tem/IP-DESK-CTRL/apt/ip-desk-ctrl-archive-keyring.gpg
    echo "deb [signed-by=/usr/share/keyrings/ip-desk-ctrl-archive-keyring.gpg] https://raw.githubusercontent.com/ic8tem/IP-DESK-CTRL/apt stable main" | sudo tee /etc/apt/sources.list.d/ip-desk-ctrl.list
    sudo apt update && sudo apt install ip-desk-ctrl
