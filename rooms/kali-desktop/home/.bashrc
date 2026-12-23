[ -f /etc/bash_completion ] && . /etc/bash_completion
alias ls="ls --color=auto" ll="ls -l" grep="grep --color=auto"

# No folder in the prompt: pwd shows it. Root is red.
if [ "$(id -u)" = 0 ]; then PS1="\[\e[1;31m\]root\[\e[0m\]# "; else PS1="\[\e[1;34m\]kali\[\e[0m\]$ "; fi

# Said once, in the first terminal.
if [ ! -e /tmp/.welcome ]; then
    touch /tmp/.welcome
    echo "This Kali reaches only your labs, by the name of the room: http://sally-shop"
    echo "The address of each running lab is under the arrow on the left edge of the screen."
    echo
fi
