using UnityEngine;
using UnityEngine.UI;
namespace Aevareth.UI
{
    public sealed partial class InventoryShopView
    {
#if UNITY_EDITOR
        public void AuthorTemplates(CommerceUiTheme theme)
        {
            if(_detailTemplate!=null&&_detail!=null&&_detailTemplate.parent!=_detail)
            {_detailTemplate.SetParent(_detail,false);_detailTemplate.gameObject.SetActive(false);}
            if(_productTemplate!=null)return;
            var templates=CommerceUi.Rect("Authored Commerce Templates",transform);templates.gameObject.SetActive(false);
            _productTemplate=CommerceUi.Button("Product Template",templates,"",theme,0,0,1,1,null,false);
            CommerceUi.Art("Product Artwork",_productTemplate.transform,null,.20f,.43f,.80f,.95f).gameObject.AddComponent<MonsterIdleMotion>();
            PrismIconGraphic.Author(_productTemplate.transform,.20f,.43f,.80f,.95f).gameObject.SetActive(false);
            CommerceUi.Text("Product Name",_productTemplate.transform,"",theme,.055f,.23f,.945f,.43f,40,true);
            CommerceUi.Text("Product State",_productTemplate.transform,"",theme,.055f,.025f,.945f,.23f,34,true);
            _targetTemplate=CommerceUi.Button("Target Template",templates,"",theme,0,0,1,1,null,true,30);
            CommerceUi.Art("Target Artwork", _targetTemplate.transform, null, .025f, .06f, .26f, .94f);
            CommerceUi.Region(_targetTemplate.GetComponentInChildren<Text>(true).rectTransform, .29f, .06f, .97f, .94f);
            _targetTemplate.GetComponentInChildren<Text>(true).alignment = TextAnchor.MiddleLeft;
            _detailTemplate=(RectTransform)CommerceUi.Surface("Commerce Detail",_detail,theme).transform;
            var parent=_detailTemplate;
            CommerceUi.CloseButton("Close Selection",parent,theme,.83f,.74f,.98f,.98f,null);
            CommerceUi.Art("Detail Artwork",parent,null,.025f,.76f,.27f,.98f).gameObject.AddComponent<MonsterIdleMotion>();
            PrismIconGraphic.Author(parent,.025f,.76f,.27f,.98f).gameObject.SetActive(false);
            CommerceUi.Text("Detail Name",parent,"",theme,.30f,.78f,.82f,.96f,42,true).alignment=TextAnchor.MiddleLeft;
            CommerceUi.Scroll("Item Effect Scroll",parent,.04f,.38f,.96f,.72f,out var content);
            var effect=CommerceUi.Text("Detail Effect",content,"",theme,0,0,1,1,40);effect.alignment=TextAnchor.UpperLeft;effect.resizeTextForBestFit=false;
            CommerceUi.Button("Decrease Quantity",parent,"−",theme,.035f,.035f,.18f,.275f,null,true,38);
            CommerceUi.Text("Purchase Quantity",parent,"",theme,.18f,.035f,.32f,.275f,40);
            CommerceUi.Button("Increase Quantity",parent,"+",theme,.32f,.035f,.465f,.275f,null,true,38);
            CommerceUi.Text("Purchase Total",parent,"",theme,.035f,.29f,.96f,.37f,40);
            CommerceUi.Button("Confirm Purchase",parent,"Buy",theme,.51f,.035f,.95f,.275f,null,true,38);
            CommerceUi.Text("Owned Count",parent,"",theme,.035f,.035f,.34f,.27f,40);
            CommerceUi.Button("Choose Item Target",parent,"Choose monster",theme,.38f,.035f,.95f,.28f,null,true,38);
            CommerceUi.Text("Battle Item Guidance",parent,"Use during your turn in battle.",theme,.04f,.29f,.96f,.42f,38);
            CommerceUi.Scroll("Owned Item Targets",parent,.04f,.04f,.96f,.72f,out var targets);
            _empty=CommerceUi.Text("Empty Category",_page,"",theme,.08f,.25f,.92f,.65f,34);_empty.gameObject.SetActive(false);
            _detailTemplate.gameObject.SetActive(false);
        }
#endif
    }
}
