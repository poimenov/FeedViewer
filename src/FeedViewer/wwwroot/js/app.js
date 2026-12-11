function AddKeydownHandler() {
  document.addEventListener('keydown', (event) => {
    if (event.key === 'ArrowUp' || event.key === 'ArrowLeft') {
      ClickFlipper("flipper-left");
    }
    if (event.key === 'ArrowDown' || event.key === 'ArrowRight') {
      ClickFlipper("flipper-right");
    }
  });
}

function ClickFlipper(direction) {
  var contentCard = document.getElementById("contentCard");
  if(contentCard == null){
    return;
  }
  var flippers = contentCard.getElementsByClassName(direction);
  if (flippers.length == 1 && !flippers[0].disabled)
  {
    flippers[0].click();
  }  
}

function SetOpenLinkProvider(provider) {
  window.openLinkProvider = provider;
  AddKeydownHandler();
}

function OpenLink() {
  if (window.openLinkProvider != null && event.target.tagName == "A" && event.target.href != "#") {
    event.preventDefault();
    window.openLinkProvider.invokeMethodAsync('OpenLink', event.target.href);
  }
}

function ScrollToSelectedItem() {
  var selected = document.getElementsByClassName('selected-channel-item');
  if(selected.length > 0) {
      selected[0].scrollIntoView({ block: "center", behavior: "smooth" });
  }
}